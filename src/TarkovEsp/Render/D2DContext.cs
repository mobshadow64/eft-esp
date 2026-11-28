using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace TarkovEsp.Render;

/// <summary>
/// D3D11 → DXGI swapchain → DComp → D2D device context.
/// Per-pixel alpha, premultiplied, FlipSequential.
/// </summary>
public sealed class D2DContext : IDisposable
{
    public ID2D1DeviceContext DeviceContext { get; private set; }
    public IDXGISwapChain1    SwapChain     { get; private set; }
    public int Width  { get; }
    public int Height { get; }

    private readonly ID3D11Device        _d3d;
    private readonly ID3D11DeviceContext _d3dContext;
    private readonly ID2D1Factory1       _d2dFactory;
    private readonly ID2D1Device         _d2dDevice;
    private readonly IDXGISwapChain1     _swapChain;
    private readonly IDCompositionDevice _dcomp;
    private readonly IDCompositionTarget _dcompTarget;
    private readonly IDCompositionVisual _dcompVisual;
    private          ID2D1Bitmap1?       _targetBmp;

    public D2DContext(nint hwnd, int width, int height)
    {
        Width  = width;
        Height = height;

        // D3D11 device — explicitly specify all args to resolve the ambiguous overload.
        // The six-arg overload: (adapter, driverType, flags, featureLevels[], out device, out deviceContext)
        var featureLevels = new Vortice.Direct3D.FeatureLevel[]
        {
            Vortice.Direct3D.FeatureLevel.Level_11_0
        };

        D3D11.D3D11CreateDevice(
            null,
            Vortice.Direct3D.DriverType.Hardware,
            DeviceCreationFlags.BgraSupport,
            featureLevels,
            out ID3D11Device? d3dDevice,
            out ID3D11DeviceContext? d3dContext);

        _d3d = d3dDevice ?? throw new InvalidOperationException("D3D11 device creation failed.");
        _d3dContext = d3dContext ?? throw new InvalidOperationException("D3D11 context creation failed.");

        // DXGI objects
        using var dxgiDevice = _d3d.QueryInterface<IDXGIDevice>();
        using var adapter    = dxgiDevice.GetAdapter();
        using var factory    = adapter.GetParent<IDXGIFactory2>();

        // Swapchain for composition
        var desc = new SwapChainDescription1
        {
            Width             = (uint)width,
            Height            = (uint)height,
            Format            = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage       = Usage.RenderTargetOutput,
            BufferCount       = 2,
            SwapEffect        = SwapEffect.FlipSequential,
            AlphaMode         = AlphaMode.Premultiplied,
            Scaling           = Scaling.Stretch,
        };
        _swapChain = factory.CreateSwapChainForComposition(_d3d, desc);
        SwapChain  = _swapChain;

        // DirectComposition
        _dcomp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgiDevice);
        _dcomp.CreateTargetForHwnd(hwnd, false, out _dcompTarget);
        _dcompVisual = _dcomp.CreateVisual();
        _dcompVisual.SetContent(_swapChain);
        _dcompTarget.SetRoot(_dcompVisual);
        _dcomp.Commit();

        // D2D — use fully-qualified PixelFormat and AlphaMode to avoid ambiguity
        // The render loop owns this context on a worker thread while the
        // launcher creates it on the UI thread, so the factory must be shared-thread safe.
        _d2dFactory   = D2D1.D2D1CreateFactory<ID2D1Factory1>(FactoryType.MultiThreaded);
        _d2dDevice    = _d2dFactory.CreateDevice(dxgiDevice);
        DeviceContext = _d2dDevice.CreateDeviceContext(DeviceContextOptions.None);

        CreateBitmap();
    }

    private void CreateBitmap()
    {
        using var surface = _swapChain.GetBuffer<IDXGISurface>(0);

        var pixFmt = new Vortice.DCommon.PixelFormat(
            Format.B8G8R8A8_UNorm,
            Vortice.DCommon.AlphaMode.Premultiplied);

        var props = new BitmapProperties1(
            pixFmt, 96f, 96f,
            BitmapOptions.Target | BitmapOptions.CannotDraw);

        _targetBmp?.Dispose();
        _targetBmp = DeviceContext.CreateBitmapFromDxgiSurface(surface, props);
        DeviceContext.Target = _targetBmp;
    }
    public void BeginFrame()
    {
        DeviceContext.BeginDraw();
        DeviceContext.Clear(new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
    }

    public void EndFrame()
    {
        DeviceContext.EndDraw();
        _swapChain.Present(1, PresentFlags.None);
    }

    public void Dispose()
    {
        _targetBmp?.Dispose();
        DeviceContext.Dispose();
        _d2dDevice.Dispose();
        _d2dFactory.Dispose();
        _dcompVisual.Dispose();
        _dcompTarget.Dispose();
        _dcomp.Dispose();
        _swapChain.Dispose();
        _d3dContext.Dispose();
        _d3d.Dispose();
    }
}
