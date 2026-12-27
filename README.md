# US4U67

**Experimental, basic** UnityScript (`.js`) support for Unity 6.7, through transpilation to C#.
Unofficial project, not affiliated with Unity Technologies.

## Install
In Unity: **Window > Package Manager > + > Install package from git URL** and paste your repository URL, ending in `.git`. Git must be installed.

If you used the old `Assets/US4U67/Editor` folder, delete that folder first. Keep `Assets/US4U67/Generated`.

## Usage
- **Create:** `Assets > Create > JavaScript (UnityScript)` (also under `Create > Scripting`)
- **Edit:** double-click a `.js` file to open US4U67 Studio. `Ctrl+S` / `Cmd+S` saves and transpiles.
- **Attach:** drag the `.js` file onto a GameObject in the Hierarchy or Inspector.
- **Sample:** import **Dancing Cube** from the package's Samples tab, then drag it onto a cube.

Generated C# is written to `Assets/US4U67/Generated`. Do not edit it.

## Supported
Typed variables, arrays, `List.<T>`, functions, Unity messages, `if`, `for`, `for in`, `while`, `do`, `switch`, `try/catch`, `yield`, `@` attributes and `import`, `class` (with `extends` / `implements`), `interface`, anonymous functions, JavaScript `Array`, and numbers or strings as conditions.

Some old APIs are rewritten: `Application.LoadLevel`, `rigidbody`, `renderer`, `collider`, `audio` and similar shortcuts, `rigidbody.velocity`, `gameObject.active`.

## Limitations
- No `eval`. Types are guessed when possible, but a variable cannot change type. Object literals only work in variable declarations.
- `Array` elements are `object`, so you may need a type cast for math.
- Only the old APIs listed above are rewritten.
- There is no full type analysis, so some problems show up as CSxxxx errors.
- Two scripts cannot share a name.
- Scripts attached in an old Unity project must be attached again.
- Every `.js` file under `Assets` is treated as UnityScript, except in `Editor`, `StreamingAssets`, `WebGLTemplates` and `node_modules`.
- If transpilation fails, the last generated C# stays active.

## Reporting issues
Include the `.js` file, the full Console message and your Unity version.
