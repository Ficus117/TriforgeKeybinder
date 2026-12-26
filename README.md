# Keybind Manager

A mod for [Triforge](https://github.com/Lejiww/Triforge) 1.0.4 (modding API 14.4).

It replaces **Change buttons** and **Turbo key** in Options > Controls with one table: **Action | KB&M | Controller**.

- **Every action has its own binding**: swing sword, use item, dash, talk, read, open chest, lift / throw, grab / pull,
  the map, the menus... with a key or mouse button, and a controller button.
- **One button can do several things.** Put swing sword, read, talk and lift on the same button: Link does what fits
  what he faces, and swings when nothing does.
- **Conflicts in red**, with the name of what else uses the key. Triforge's reserved keys (save states, pause...) count.
- **Save and quit, and the pause menu**, take several inputs held together (two to four to save and quit, up to four to pause).
- **Turbo has two lines**: *hold* (faster while it is down, the key left of 1 at first) and *toggle* (one press on, another
  off, empty at first). Use either or both, on a key, a mouse button or a controller button. How fast it goes is still
  Turbo speed, in Options > Controls.
- **Your mods' keys** are in the same table, for the mods that work with it.
- **Extra controller buttons (Android)**: Home, Back and other buttons Triforge does not know can be used.
- **A button tester** (Options > Mods > Keybind Manager) shows what each button of your controller sends.

![Sword and dash on the same key](docs/keys.png)

## Install

**[Download KeybindManager-0.4.3.tfmod](https://github.com/Ficus117/TriforgeKeybinder/raw/main/download/KeybindManager-0.4.3.tfmod)**

In the Triforge launcher: **My mods** > **+ Add a .tfmod**, then **Install...** and tick a profile.
In the game: **Options > Controls > Keybinds**. Your present buttons are kept until you change them.

## Which mods are listed

- [Item Map and Checklist](https://github.com/Ficus117/LTTPItemChecklist). Use 1.1.0 or later to change all of its keys and buttons.
- Any mod that uses `ModKey.cs` (below).

Other mods are not listed, and their keys are not checked for conflicts. The one exception is the Randomizer: its
tracker's keys (Tab, left trigger) cannot be changed, but you are warned when something else gets them.

## Good to know

- **Tested on PC and Android 15.** Reading signs, swimming and mouse buttons were only tried in a simulation.
- Moving and the pause menu take keyboard keys, not mouse buttons. Mouse buttons are for computers.
- With sword and talk on one button, the sword comes about 1/30 of a second later when someone is close by.
- Some controllers' back paddles (the Razer Raiju Mobile's M1 to M4) send a copy of another button, or nothing. No mod
  can tell a copy from the button itself: the button tester shows which yours do.

## For mod makers

1. **Copy one file**, [`ForModders/ModKey.cs`](ForModders/ModKey.cs), into your project.
2. **Declare each key in `Load`** instead of writing it in your code:

```csharp
private ModKey _open;

public override void Load(ModContext context)
{
    // its ID, the name players see, the key at first (a controller button can follow: "Lb", "L3"...)
    _open = new ModKey(context, "open", "Open my screen", Keys.J);
}
```

3. **Check it once a frame**, where your mod already runs its updates:

```csharp
if (_open.Pressed()) OpenMyScreen();
```

4. **Publish as usual.** The file is built into your mod. Do not list the Keybind Manager as a dependency.

With the Keybind Manager installed, your keys are in its table. Without it, your mod works with the same keys.

- Never change a key's ID after a release: players would lose their own key.
- `Keys.None` or `""`: no key, or no controller button, at first.
- A key that only works in one of your own screens: add `scope: "MyModScreen"`. It is then not compared with the keys used while playing.
- R3 opens Triforge's pause menu at first: choose another.

## Build

On Windows with the .NET 9 SDK: `dotnet build` (it asks where Triforge is), then
`dotnet publish -p:PublishProfile=Triforge` makes the `.tfmod`.

## License

MIT, see [LICENSE](LICENSE). The build files come from Triforge's mod template, by Lejiww
([THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)).

Fan-made, and not linked to Nintendo in any way. No ROM and no file of the game is here.
