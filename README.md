# Keybind Manager

A mod for [Triforge](https://github.com/Lejiww/Triforge) 1.0.0 (modding API 14.3).

- **Every key and button in one list**: Triforge's own and your mods', keyboard and controller side by side.
- **Conflicts in red**, with the name of what else uses the key. Triforge's reserved keys (save states, pause...) count.
- **Change any of them there**: choose it, press the new key or button.
- **Extra controller buttons (Android)**: give Home, Back and other buttons Triforge does not know an action.
- **A button tester** shows what each button of your controller sends.

![Two actions on the same key](docs/keys.png)

## Install

**[Download KeybindManager-0.2.0.tfmod](https://github.com/Ficus117/TriforgeKeybinder/raw/main/download/KeybindManager-0.2.0.tfmod)**

In the Triforge launcher: **My mods** > **+ Add a .tfmod**, then **Install...** and tick a profile.
In the game: **Options > Mods > Keybind Manager > Keys and buttons**.

## Which mods it knows

| Mod | |
|---|---|
| [Item Map and Checklist](https://github.com/Ficus117/LTTPItemChecklist) | Shown and changed here |
| Randomizer | Shown (Tab, left trigger); its keys cannot be changed |
| A mod that uses `ModKey.cs` (below) | Shown and changed here |
| Any other | One line where you note its key yourself, to be warned of conflicts. It does not change that mod |

## Good to know

- Version 0.2.0 is new: the extra buttons on Android have not been tried on many phones and controllers yet.
- An extra button stands for the button or key its action has now, and follows when you change that.
- Some controllers' back paddles (the Razer Raiju Mobile's M1 to M4) send a copy of another button, or nothing. No mod
  can tell a copy from the button itself: the button tester shows which yours do.

## For mod makers

Copy [`ForModders/ModKey.cs`](ForModders/ModKey.cs) into your mod. It works alone; your mod does not need this one.

```csharp
private ModKey _open;

public override void Load(ModContext context)
{
    _open = new ModKey(context, "open", "Open my screen", Keys.J, "R3");
    // then, each frame: if (_open.Pressed()) ...
}
```

It keeps the player's choice in your mod's settings and appears in the manager by itself.

## Build

On Windows with the .NET 9 SDK: `dotnet build` (it asks where Triforge is), then
`dotnet publish -p:PublishProfile=Triforge` makes the `.tfmod`.

## License

MIT, see [LICENSE](LICENSE). The build files come from Triforge's mod template, by Lejiww
([THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)).

Fan-made, and not linked to Nintendo in any way. No ROM and no file of the game is here.
