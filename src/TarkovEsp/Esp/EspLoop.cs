using System.Numerics;
using TarkovEsp.Game;
using TarkovEsp.Mem;
using TarkovEsp.Offsets;
using TarkovEsp.Render;

namespace TarkovEsp.Esp;

/// <summary>
/// Two-thread ESP loop.
/// Reader thread  → builds Snapshot, publishes via Volatile.Write.
/// Render thread  → consumes last Snapshot, calls Features.Draw. Never touches IMemory.
/// </summary>
public sealed class EspLoop : IDisposable
{
    private readonly IMemory        _mem;
    private readonly OffsetRoot     _off;
    private readonly GomResolver    _gom;
    private readonly EntityReader   _entities;
    private readonly CameraReader   _camera;
    private readonly D2DContext     _d2d;
    private readonly Painter        _painter;
    private readonly OverlayWindow  _overlay;
    private readonly AppConfig      _cfg;
    private readonly Action<string> _log;

    private Snapshot _snap = Snapshot.Empty;

    private Thread?              _readerThread;
    private Thread?              _renderThread;
    private CancellationTokenSource _cts = new();

    private ulong _gameWorld;
    private ulong _cameraManager;
    private int   _failStreak;
    private const int MaxFail = 30;

    // unique exception stacks we have already logged (avoid log spam)
    private readonly HashSet<string> _loggedStacks = new(StringComparer.Ordinal);

    public EspLoop(
        IMemory       mem,
        OffsetRoot    off,
        GomResolver   gom,
        EntityReader  entities,
        CameraReader  camera,
        D2DContext    d2d,
        Painter       painter,
        OverlayWindow overlay,
        AppConfig     cfg,
        Action<string> log)
    {
        _mem      = mem;
        _off      = off;
        _gom      = gom;
        _entities = entities;
        _camera   = camera;
        _d2d      = d2d;
        _painter  = painter;
        _overlay  = overlay;
        _cfg      = cfg;
        _log      = log;
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();

        _readerThread = new Thread(ReaderLoop)
        {
            IsBackground = true,
            Name         = "EspReader"
        };
        _renderThread = new Thread(RenderLoop)
        {
            IsBackground = true,
            Name         = "EspRender"
        };

        _readerThread.Start();
        _renderThread.Start();
    }

    public void Stop()
    {
        _cts.Cancel();
        _readerThread?.Join(3000);
        _renderThread?.Join(3000);
    }

    public void Dispose()
    {
        Stop();
        _cts.Dispose();
    }

    // ── reader ────────────────────────────────────────────────────────────────

    private void ReaderLoop()
    {
        var token = _cts.Token;

        while (!token.IsCancellationRequested)
        {
            try
            {
                ReaderFrame();
                _failStreak = 0;
                _gom.RecordSuccess();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _failStreak++;
                _gom.RecordFailure();

                var stack = ex.GetType().Name + ex.StackTrace;
                if (_loggedStacks.Add(stack))
                    _log($"[Reader] {ex.GetType().Name}: {ex.Message}");

                if (_failStreak >= MaxFail)
                {
                    _log("[Reader] 30 consecutive failures — re-resolving GOM/GameWorld.");
                    _gameWorld     = 0;
                    _cameraManager = 0;
                    _failStreak    = 0;
                }

                Thread.Sleep(50);
            }
        }
    }

    private void ReaderFrame()
    {
        // ── GOM ──────────────────────────────────────────────────────────────
        var gom = _gom.Resolve();
        if (gom == 0)
        {
            Volatile.Write(ref _snap, Snapshot.Empty);
            Thread.Sleep(250);
            return;
        }

        // ── GameWorld ─────────────────────────────────────────────────────────
        if (_gameWorld == 0)
            _gameWorld = FindGameWorld(gom);
        if (_gameWorld == 0)
        {
            Volatile.Write(ref _snap, Snapshot.Empty);
            Thread.Sleep(100);
            return;
        }

        // ── CameraManager ─────────────────────────────────────────────────────
        if (_cameraManager == 0)
            _cameraManager = FindCameraManager(gom);

        // ── MainPlayer ────────────────────────────────────────────────────────
        var localPlayer = _mem.ReadPtr(_gameWorld + _off.GW_MainPlayer);
        if (localPlayer == 0)
        {
            _gameWorld = 0;
            _cameraManager = 0;
            Volatile.Write(ref _snap, Snapshot.Empty);
            Thread.Sleep(100);
            return;
        }
        var localCc     = localPlayer != 0
            ? _mem.ReadPtr(localPlayer + _off.Plr_CharacterController) : 0;
        var localPos    = localCc != 0
            ? _mem.Read<Vector3>(localCc + _off.SCC_CurrentPosition) : Vector3.Zero;

        // ── Entities ──────────────────────────────────────────────────────────
        var ents = _entities.Read(_gameWorld, localPlayer, localPos, _cfg.MaxDistance);

        // ── Camera matrices ───────────────────────────────────────────────────
        float[] view = new float[16];
        float[] proj = new float[16];
        if (_cameraManager == 0 || !_camera.TryRead(_cameraManager, out view, out proj))
        {
            _cameraManager = 0;
            Volatile.Write(ref _snap, Snapshot.Empty);
            Thread.Sleep(100);
            return;
        }

        // ── Publish ───────────────────────────────────────────────────────────
        var snap = new Snapshot(ents, view, proj);
        Volatile.Write(ref _snap, snap);
    }

    // ── render ────────────────────────────────────────────────────────────────

    private void RenderLoop()
    {
        var token = _cts.Token;

        while (!token.IsCancellationRequested)
        {
            try
            {
                var snap = Volatile.Read(ref _snap);
                _d2d.BeginFrame();
                try
                {
                    Features.Draw(snap, _painter, _overlay.Width, _overlay.Height, _cfg);
                }
                finally
                {
                    _d2d.EndFrame();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                var stack = ex.GetType().Name + ex.StackTrace;
                if (_loggedStacks.Add(stack))
                    _log($"[Render] {ex.GetType().Name}: {ex.Message}");
            }

            // ~60 fps
            Thread.Sleep(16);
        }
    }

    // ── GOM walkers ───────────────────────────────────────────────────────────

    private ulong FindGameWorld(ulong gom)
    {
        var node = _mem.ReadPtr(gom + 0x10);
        for (int i = 0; node != 0 && i < 200_000; i++)
        {
            var native = _mem.ReadPtr(node + _off.Unity_ComponentNative);
            if (native != 0)
            {
                var klass   = _mem.Read<ulong>(native);
                var namePtr = klass != 0 ? _mem.ReadPtr(klass + _off.Unity_KlassName) : 0;
                if (namePtr != 0)
                {
                    var name = _mem.ReadUtf16(namePtr, 64);
                    if (name == "EFT.GameWorld") return native;
                }
            }
            node = _mem.ReadPtr(node + _off.GO_NextObject);
        }
        return 0;
    }

    private ulong FindCameraManager(ulong gom)
    {
        var node = _mem.ReadPtr(gom + 0x10);
        for (int i = 0; node != 0 && i < 200_000; i++)
        {
            var native = _mem.ReadPtr(node + _off.Unity_ComponentNative);
            if (native != 0)
            {
                var klass   = _mem.Read<ulong>(native);
                var namePtr = klass != 0 ? _mem.ReadPtr(klass + _off.Unity_KlassName) : 0;
                if (namePtr != 0)
                {
                    var name = _mem.ReadUtf16(namePtr, 64);
                    if (name == "EFT.CameraControl.CameraManager") return native;
                }
            }
            node = _mem.ReadPtr(node + _off.GO_NextObject);
        }
        return 0;
    }
}
