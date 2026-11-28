namespace TarkovEsp.Offsets;

/// <summary>
/// Flat POCO populated by OffsetLoader from offsets.json.
/// Every field that is needed at runtime must be listed here;
/// a missing key in the JSON causes a startup failure.
/// </summary>
public sealed class OffsetRoot
{
    // ── unity ────────────────────────────────────────────────────────────────
    public ulong Unity_ListItems        { get; set; }
    public ulong Unity_ListSize         { get; set; }
    public ulong Unity_ArrayFirst       { get; set; }
    public ulong Unity_StringLen        { get; set; }
    public ulong Unity_StringChars      { get; set; }
    public ulong Unity_ComponentNative  { get; set; }
    public ulong Unity_KlassName        { get; set; }
    public ulong Unity_KlassNs          { get; set; }
    public ulong Unity_KlassStaticFields{ get; set; }
    public ulong Unity_NativeXformPos   { get; set; }

    // ── native_camera ────────────────────────────────────────────────────────
    public ulong NativeCam_View         { get; set; }
    public ulong NativeCam_Proj         { get; set; }

    // ── game_object ──────────────────────────────────────────────────────────
    public ulong GO_NextObject          { get; set; }
    public ulong GO_Components          { get; set; }

    // ── native_transform ─────────────────────────────────────────────────────
    public ulong NXform_LocalPosition   { get; set; }
    public ulong NXform_LocalRotation   { get; set; }
    public ulong NXform_Father          { get; set; }
    public ulong NXform_Matrix          { get; set; }

    // ── game_world ────────────────────────────────────────────────────────────
    public ulong GW_MainPlayer          { get; set; }
    public ulong GW_AllAlivePlayersList { get; set; }
    public ulong GW_RegisteredPlayers   { get; set; }

    // ── player ───────────────────────────────────────────────────────────────
    public ulong Plr_CharacterController{ get; set; }
    public ulong Plr_MovementContext    { get; set; }
    public ulong Plr_PlayerBody         { get; set; }
    public ulong Plr_IsYourPlayer       { get; set; }
    public ulong Plr_PlayerBones        { get; set; }
    public ulong Plr_Profile            { get; set; }
    public ulong Plr_HealthController   { get; set; }

    // ── simple_character_controller ──────────────────────────────────────────
    public ulong SCC_CurrentPosition    { get; set; }

    // ── player_body ──────────────────────────────────────────────────────────
    public ulong Body_MeshTransform     { get; set; }
    public ulong Body_PlayerBones       { get; set; }

    // ── player_bones ─────────────────────────────────────────────────────────
    public ulong Bones_Head             { get; set; }
    public ulong Bones_Neck             { get; set; }
    public ulong Bones_Pelvis           { get; set; }
    public ulong Bones_LeftShoulder     { get; set; }
    public ulong Bones_RightShoulder    { get; set; }
    public ulong Bones_LeftThigh1       { get; set; }
    public ulong Bones_RightThigh1      { get; set; }
    public ulong Bones_Spine1           { get; set; }
    public ulong Bones_Ribcage          { get; set; }

    // ── profile ───────────────────────────────────────────────────────────────
    public ulong Prof_Info              { get; set; }

    // ── profile_info ─────────────────────────────────────────────────────────
    public ulong ProfInfo_Nickname      { get; set; }

    // ── camera_manager ───────────────────────────────────────────────────────
    public ulong CamMgr_Camera          { get; set; }

    // ── camera_component ─────────────────────────────────────────────────────
    public ulong CamComp_Native         { get; set; }
}
