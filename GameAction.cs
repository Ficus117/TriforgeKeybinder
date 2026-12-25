using Buttons = Triforge.Api.Buttons;

namespace KeybindManager;

internal enum ActKind
{
    /// <summary>Works anywhere: one of these for each input.</summary>
    Always,
    /// <summary>Works by what Link faces or does: it can share its input with any other, it goes first when it applies.</summary>
    Facing,
    /// <summary>In the game's menus and texts.</summary>
    Menu,
}

/// <summary>What the game does with its buttons, each thing apart. Button: the console's button the game waits for.</summary>
internal sealed record GameAction(string Id, string Group, string Name, Buttons Button, ActKind Kind, string Note = "")
{
    private const string Fight = "Sword and items", Face = "What Link faces", Screens = "Screens", Menus = "Menus and text";
    private const string Shares = "Can share a button with any other action: this comes first when Link can do it.";

    public static readonly GameAction[] All =
    {
        new("slash", Fight, "Swing sword", Buttons.B, ActKind.Always, "Hold it for the spin attack."),
        new("item", Fight, "Use item", Buttons.Y, ActKind.Always),
        new("dash", Fight, "Dash", Buttons.A, ActKind.Always, "With the Pegasus Boots. Hold it to run."),
        new("talk", Face, "Talk / interact", Buttons.A, ActKind.Facing, Shares),
        new("read", Face, "Read", Buttons.A, ActKind.Facing, Shares),
        new("open", Face, "Open chest", Buttons.A, ActKind.Facing, Shares),
        new("lift", Face, "Lift / throw", Buttons.A, ActKind.Facing, Shares),
        new("grab", Face, "Grab / pull", Buttons.A, ActKind.Facing, Shares),
        new("swim", Face, "Swim faster", Buttons.A, ActKind.Facing, Shares),
        new("inventory", Screens, "Item menu", Buttons.Start, ActKind.Always),
        new("map", Screens, "Map", Buttons.X, ActKind.Always),
        new("save", Screens, "Save menu", Buttons.Select, ActKind.Always),
        new("l", Screens, "Previous item (L)", Buttons.L, ActKind.Always, "With the option to switch items with L and R."),
        new("r", Screens, "Next item (R)", Buttons.R, ActKind.Always, "With the option to switch items with L and R."),
        new("confirm", Menus, "Confirm", Buttons.A, ActKind.Menu),
        new("cancel", Menus, "Back", Buttons.B, ActKind.Menu),
    };

    public static GameAction Of(string id) => All.First(a => a.Id == id);
}
