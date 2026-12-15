# Emoji

An [Ignis](https://brudvik.com/ignis) plugin (`ignis.emoji`) that finds an emoji by name or keyword and copies or pastes it. It needs Ignis 2.2.0 or later.

## Using it

Type `emoji` and a word. The list shows the matching emoji, best first, up to 50.

```
emoji fire        🔥  fire
emoji thumbs      👍  thumbs up
emoji heart       ❤️  red heart, and other hearts
emoji red heart   every word must match
```

- The name is Unicode's (CLDR) short name for the emoji, in English. A word also matches the emoji's keywords, so `emoji lol` finds the laughing faces.
- An exact name comes first, then names that start with the word, then names that have it at the start of a later word, then names that contain it, then keywords. Case does not matter. A few very common emoji (the red heart, the fire, the smileys) are lifted a little among equal matches.
- A row shows the emoji and its name; under it are its group and up to four keywords.
- `emoji` alone lists about 20 common smileys and hands.
- One entry for each emoji: the skin-tone and hair variants are not listed.

| Key | Action |
| --- | --- |
| Enter | Copy the emoji to the clipboard |
| Alt+V | Paste it into the window that was in front before Ignis opened |

Enter, a click and the actions menu (Tab) use Ignis's usual meanings; the plugin adds no other keys. If Ignis cannot paste (for example there is no window to paste into), nothing is pasted: use Enter to copy instead.

## Data

The list is Emoji 15.1 (the version Windows 11's emoji font shows), about 1,900 emoji, built into the plugin as one resource. There is no download at run time and the plugin asks for no network access. It is read in the background when the plugin starts, so the first search is quick.

To make the list again (for a newer Emoji version), put the new `emoji-test.txt` and the CLDR `annotations.json` and `annotationsDerived.json` in `tools\sources\` (the addresses are in `THIRD-PARTY-NOTICES.md`; the derived file is `cldr-json/cldr-annotations-derived-full/annotationsDerived/en/annotations.json`) and run:

```
pwsh tools\generate-data.ps1
```

It writes `emoji.tsv`: one line for each fully-qualified emoji, without skin-tone and hair variants, with its CLDR name, group and keywords. Then run the tests; they check the count, the names and that no emoji is listed twice.

The data comes from the Unicode Consortium and is used under the Unicode License v3: see `THIRD-PARTY-NOTICES.md`.

## Permissions

- `paste`: to paste the chosen emoji into the window that was in front (Alt+V).
- `clipboard`: Ignis puts the emoji on the clipboard when it pastes; the plugin itself reads nothing from the clipboard. Enter's copy is done by Ignis.

## What it reads or changes

Nothing on the PC apart from what you choose: Enter or Alt+V puts the emoji on the clipboard, and Alt+V also pastes it (the clipboard's old text is put back by Ignis when it can). The plugin keeps no history and writes no files, except its log.

## Building and releasing

The plugin is built with the Ignis Plugin SDK (`Ignis.Plugins.Sdk` 1.1.0) as a Native AOT executable.

```
dotnet build
dotnet test tests\Ignis.Plugin.Emoji.Tests
dotnet publish -c Release
```

`dotnet publish -c Release` writes the installable package `bin\Release\ignis.emoji-1.0.0.zip`. You need the .NET 10 SDK and the C++ build tools (the "Desktop development with C++" workload).

## License

MIT, see `LICENSE`. The emoji data is under the Unicode License v3, see `THIRD-PARTY-NOTICES.md`.
