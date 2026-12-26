# US4U67

**Experimental, basic** UnityScript (`.us`) support for Unity 6.7, through transpilation to C#.
Unofficial project, not affiliated with Unity Technologies.

## Install
In Unity: **Window > Package Manager > + > Install package from git URL** and paste your repository URL, ending in `.git`. Git must be installed.

If you used the old `Assets/US4U67/Editor` folder, delete that folder first. Keep `Assets/US4U67/Generated`.

## Usage
- **Create:** `Assets > Create > Scripting > UnityScript Behaviour`
- **Edit:** double-click a `.us` file to open US4U67 Studio. `Ctrl+S` / `Cmd+S` saves and transpiles.
- **Attach:** drag the `.us` file onto a GameObject in the Hierarchy or Inspector.
- **Sample:** import **Dancing Cube** from the package's Samples tab, then drag it onto a cube.

Generated C# is written to `Assets/US4U67/Generated`. Do not edit it.

## Supported
Typed variables, arrays, `List.<T>`, functions, Unity messages, `if`, `for`, `for in`, `while`, `do`, `switch`, `try/catch`, `yield`, `@` attributes and `import`.

## Limitations
- No `eval`, JavaScript `Array`/`Function`, anonymous or nested functions, `class`/`interface` inside `.us`, or dynamic typing.
- Removed Unity APIs (such as `Application.LoadLevel`) are not upgraded.
- There is no full type analysis, so some problems show up as CSxxxx errors.
- Two `.us` files cannot share a name.
- Renaming or moving a `.us` file may disconnect attached components.
- If transpilation fails, the last generated C# stays active.

## Reporting issues
Include the `.us` file, the full Console message and your Unity version.
