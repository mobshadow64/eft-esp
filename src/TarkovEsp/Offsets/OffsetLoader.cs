using System.Text.Json;
using System.Text.Json.Nodes;

namespace TarkovEsp.Offsets;

/// <summary>
/// Loads offsets.json, parses hex strings to ulong, and populates OffsetRoot.
/// A missing key throws at startup — better than a silent null deref later.
/// </summary>
public static class OffsetLoader
{
    public static OffsetRoot Load(string path)
    {
        var json = File.ReadAllText(path);
        var doc  = JsonNode.Parse(json)
                   ?? throw new InvalidDataException("offsets.json parsed as null.");

        var off = doc["offsets"]
                  ?? throw new InvalidDataException("offsets.json missing 'offsets' section.");

        return new OffsetRoot
        {
            // unity
            Unity_ListItems         = Hex(off, "unity", "list_items"),
            Unity_ListSize          = Hex(off, "unity", "list_size"),
            Unity_ArrayFirst        = Hex(off, "unity", "array_first"),
            Unity_StringLen         = Hex(off, "unity", "string_len"),
            Unity_StringChars       = Hex(off, "unity", "string_chars"),
            Unity_ComponentNative   = Hex(off, "unity", "component_native"),
            Unity_KlassName         = Hex(off, "unity", "klass_name"),
            Unity_KlassNs           = Hex(off, "unity", "klass_ns"),
            Unity_KlassStaticFields = Hex(off, "unity", "klass_static_fields"),
            Unity_NativeXformPos    = Hex(off, "unity", "native_xform_pos"),

            // native_camera
            NativeCam_View          = Hex(off, "native_camera", "view"),
            NativeCam_Proj          = Hex(off, "native_camera", "proj"),

            // game_object
            GO_NextObject           = Hex(off, "game_object", "next_object"),
            GO_Components           = Hex(off, "game_object", "components"),

            // native_transform
            NXform_LocalPosition    = Hex(off, "native_transform", "local_position"),
            NXform_LocalRotation    = Hex(off, "native_transform", "local_rotation"),
            NXform_Father           = Hex(off, "native_transform", "father"),
            NXform_Matrix           = Hex(off, "native_transform", "matrix"),

            // game_world
            GW_MainPlayer           = Hex(off, "game_world", "MainPlayer"),
            GW_AllAlivePlayersList  = Hex(off, "game_world", "AllAlivePlayersList"),
            GW_RegisteredPlayers    = Hex(off, "game_world", "RegisteredPlayers"),

            // player
            Plr_CharacterController = Hex(off, "player", "characterController"),
            Plr_MovementContext     = Hex(off, "player", "MovementContext"),
            Plr_PlayerBody          = Hex(off, "player", "playerBody"),
            Plr_IsYourPlayer        = Hex(off, "player", "IsYourPlayer"),
            Plr_PlayerBones         = Hex(off, "player", "PlayerBones"),
            Plr_Profile             = Hex(off, "player", "Profile"),
            Plr_HealthController    = Hex(off, "player", "healthController"),

            // simple_character_controller
            SCC_CurrentPosition     = Hex(off, "simple_character_controller", "currentPosition"),

            // player_body
            Body_MeshTransform      = Hex(off, "player_body", "meshTransform"),
            Body_PlayerBones        = Hex(off, "player_body", "PlayerBones"),

            // player_bones
            Bones_Head              = Hex(off, "player_bones", "Head"),
            Bones_Neck              = Hex(off, "player_bones", "Neck"),
            Bones_Pelvis            = Hex(off, "player_bones", "Pelvis"),
            Bones_LeftShoulder      = Hex(off, "player_bones", "LeftShoulder"),
            Bones_RightShoulder     = Hex(off, "player_bones", "RightShoulder"),
            Bones_LeftThigh1        = Hex(off, "player_bones", "LeftThigh1"),
            Bones_RightThigh1       = Hex(off, "player_bones", "RightThigh1"),
            Bones_Spine1            = Hex(off, "player_bones", "Spine1"),
            Bones_Ribcage           = Hex(off, "player_bones", "Ribcage"),

            // profile
            Prof_Info               = Hex(off, "profile", "Info"),

            // profile_info
            ProfInfo_Nickname       = Hex(off, "profile_info", "Nickname"),

            // camera_manager
            CamMgr_Camera           = Hex(off, "camera_manager", "Camera"),

            // camera_component
            CamComp_Native          = Hex(off, "camera_component", "native"),
        };
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static ulong Hex(JsonNode root, string section, string key)
    {
        var sec = root[section]
                  ?? throw new InvalidDataException(
                         $"offsets.json: section '{section}' not found.");

        var node = sec[key]
                   ?? throw new InvalidDataException(
                          $"offsets.json: key '{section}.{key}' not found.");

        var raw = node.GetValue<string>().TrimStart('0', 'x').Trim();
        if (!ulong.TryParse(raw, System.Globalization.NumberStyles.HexNumber, null, out var v))
            throw new InvalidDataException(
                $"offsets.json: '{section}.{key}' = '{raw}' is not a valid hex value.");

        return v;
    }
}
