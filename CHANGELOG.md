# Changelog

## 0.5.2
- Add icons to the Undo and Redo buttons.

## 0.5.1
- Fix int += float, mixed int/float parameters, and a confusing error for fields using fields.
- Other text files keep their Inspector preview; the Studio lists only UnityScript files.
- Studio has its own undo history with Undo / Redo buttons.

## 0.5.0
- Guess types of untyped variables, parameters and return values.
- `function get` / `function set` properties.
- `GetChildCount` and `DestroyObject` are rewritten.
- Undo / redo in US4U67 Studio.

## 0.4.5
- Fix duplicated cursor and selection in US4U67 Studio.

## 0.4.4
- Selected text is drawn in white on blue; the Studio shows its version.

## 0.4.2
- Draw the Studio cursor and selection so they stay visible; add a "Colors" toggle.

## 0.4.1
- Fix invisible cursor and text selection in US4U67 Studio.

## 0.4.0
- Syntax colors and word suggestions in US4U67 Studio.
- Object literals `{ a: 1 }` become `Hashtable`.
- Automatic float-to-int and `Array` element conversion in assignments.
- `Random.RandomRange` and `Application.CaptureScreenshot` are rewritten.

## 0.3.0
- JavaScript `Array`, anonymous functions, `interface` / `implements`.
- Classes and enums are visible to other scripts; coroutines can be started on another script.
- Numbers and strings work as conditions. `#if` / `#region` are preserved.
- More old APIs. Plain JavaScript files are skipped.
- Built-in editor icons in US4U67 Studio.

## 0.2.2
- Fix renaming a script disconnecting attached components.
- Fix wrong script path in Console messages.

## 0.2.1
- Fix compile error in US4U67 Studio that hid the Create menu entries.

## 0.2.0
- **Breaking:** scripts are now `.js`; `.us` is no longer read. Rename beta files to `.js`.
- New "JavaScript (UnityScript)" menu entry and new icon.
- `class` / `extends` support.
- Rewrites some removed Unity APIs.
- Renaming or moving a script tries to keep attached components.

## 0.1.0
- First experimental release.
