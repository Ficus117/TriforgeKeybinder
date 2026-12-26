using System.Reflection;
using Triforge.Api;

namespace KeybindManager;

/// <summary>The game as it runs.</summary>
internal sealed class World : IWorld
{
    // Mods are given the game's memory, not its functions: this one is reached by name.
    private static readonly Assembly kGame = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetType("Triforge.ZeldaGame.Player") != null);
    private static readonly Func<byte> s_look = kGame?.GetType("Triforge.ZeldaGame.Player").GetMethod("Link_HandleLiftables", Type.EmptyTypes)?.CreateDelegate<Func<byte>>();
    private readonly byte[] _keep = new byte[Game.Memory.g_ram.Length];

    private static GameMemory Ram => Game.Memory;
    public static bool Works => s_look != null;

    private (byte, byte, byte, byte, byte, byte) _was;

    public bool Playing => Ram.main_module_index is 7 or 9 or 11;
    public bool InFile => Ram.main_module_index is >= 5 and not 20;
    public bool InText => Ram.main_module_index == 14 && Ram.submodule_index == 2;
    public bool Carrying => (Ram.link_state_bits & 0x80) != 0;
    public bool Swimming => Ram.link_player_handler_state == 4;

    // The game's own look at what is before Link, then its memory put back: nothing is done yet.
    public string Faces()
    {
        if (Ram.link_need_for_pullforrupees_sprite != 0 && Ram.link_direction_facing == 0 || Ram.link_is_near_moveable_statue != 0) return "grab";
        if ((Ram.flag_is_ancilla_to_pick_up | Ram.flag_is_sprite_to_pick_up) != 0) return "lift";
        Array.Copy(Ram.g_ram, _keep, _keep.Length);
        try
        {
            return s_look() switch { 1 => "lift", 3 or 6 or 7 => "grab", 4 => "read", 5 => "open", _ => "dash" };
        }
        finally { Array.Copy(_keep, Ram.g_ram, _keep.Length); }
    }

    // The game's mark for "this press of A was already seen": Link passes it over, the people and things about him do not look at it.
    public void OnlyOthers() => Ram.bitfield_for_a_button |= 0x80;
    public bool Swinging => Ram.button_b_frames != 0;

    // Someone or something harmless close by (the game's own mark: an enemy hurts to touch), or a follower: else nobody can answer.
    public bool Company
    {
        get
        {
            if (Ram.follower_indicator != 0) return true;
            for (int k = 0; k < 16; k++)
            {
                if (Ram.sprite_state[k] == 0 || (Ram.sprite_flags2[k] & 0x80) == 0) continue;
                int x = Ram.sprite_x_lo[k] | Ram.sprite_x_hi[k] << 8, y = Ram.sprite_y_lo[k] | Ram.sprite_y_hi[k] << 8;
                if (Math.Abs((short)(x - Ram.link_x_coord)) < 56 && Math.Abs((short)(y - Ram.link_y_coord)) < 56) return true;
            }
            foreach (var s in Game.Actors.ModSprites)    // the mods' own people
                if (Math.Abs(s.X - Ram.link_x_coord) < 56 && Math.Abs(s.Y - Ram.link_y_coord) < 56) return true;
            return false;
        }
    }

    private static (byte, byte, byte, byte, byte, byte) Now => (Ram.main_module_index, Ram.submodule_index, Ram.link_player_handler_state, Ram.follower_indicator, Ram.flag_is_link_immobilized, Ram.item_receipt_method);
    public void Note() => _was = Now;
    // it moved something on, or holds Link's hands (a lever)
    public bool Answered => Now != _was || Ram.byte_7E0379 != 0;
}
