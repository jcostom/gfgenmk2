# Gridfinity Mk2

> [!WARNING]
> **Work in progress.** Options and defaults may still change, and updating can alter bins you have
> already made. Print one small bin and check the fit before you print a batch.

Two Onshape custom features for [Gridfinity](https://gridfinity.xyz):

- **Gridfinity Bin Mk2** makes bins with fractional heights and adjustable wall thickness. A 3.5U bin
  is as easy as a 3U one.
- **Gridfinity Base Mk2** makes the baseplates, with optional magnets and filler space.

They work on their own and with other standard Gridfinity parts.

**[User guide (PDF)](docs/gridfinity-mk2-guide.pdf):** how to use both features, with pictures and examples.

## Install

The features consist of three Feature Studios, which have to be in the same Onshape document:

| Feature Studio | Code | Icon |
| --- | --- | --- |
| Common, shared by both features | [gfmk2-common.fs](gfmk2-common.fs) | |
| Bin | [gfmk2-bin.fs](gfmk2-bin.fs) | <img src="imgAssets/bin-icon.svg" width="32" height="32" alt=""> [bin-icon.svg](imgAssets/bin-icon.svg) |
| Base | [gfmk2-base.fs](gfmk2-base.fs) | <img src="imgAssets/base-icon.svg" width="32" height="32" alt=""> [base-icon.svg](imgAssets/base-icon.svg) |

1. Create the Feature Studios and replace their contents with the code. You can leave out the bin or the
   base, but not the common one.
2. Import the SVG files into the same document. Each becomes its own tab.
3. In the bin and the base, replace the imports of the common code and the icon, as described below.
4. Commit all of them, then add the bin and base features to your toolbar as custom features.

### Imports

The bin and the base each have two imports near the top with IDs that only work in the author's Onshape
document: one for the common code and one for the icon. To replace them:

1. Delete the `import(...)` line below "Shared code". With the cursor in its place, use the import button
   to select the Feature Studio with the common code. Onshape inserts a new `import(...)` line.
2. Do the same for the `BinIcon::import(...)` line and the tab of the icon, then put `BinIcon::` in front of
   the new line. In the base, this is `BaseIcon::`.

To go without an icon, delete its import and the `"Icon"` line just above the feature. Onshape then shows
its generic icon.

When you paste in a newer version, keep your own import lines.

## Bin options

| Option | Default | Range |
| --- | --- | --- |
| Style | Classic | Classic, Light (hollow feet) or Solid |
| Width and length | 1 cell | 1 to 42 cells of 42 mm |
| Height | 3U | 1U to 100U, rounded to 2 decimal places; 1U is 7 mm |
| Wall thickness | 1.2 mm | 0.8 to 4 mm; also sets the floor of Light bins |
| Inside fillet | 0.6 mm | Classic only, where the floor, walls and dividers meet; 0 to 2 mm, reduced where it does not fit |
| Divider thickness | 0.8 mm | 0.4 to 4 mm |
| Stacking lip | On | Adds 4.4 mm to the height |
| Label shelf | Off | 3 to 25 mm deep, at the back or in every row |
| Scoop | Off | Classic only, at the front or in every row |
| Magnet holes | Off | Classic and Solid; 6 x 3 mm magnets by default, 1 to 9 mm diameter, 1 to 5 mm deep |
| Magnet diameter clearance | 0.1 mm | 0 to 0.5 mm, added to the magnet diameter |
| Screw holes | Off | Classic and Solid; M3 (2.8 mm hole), M4 (3.7 mm), M5 (4.6 mm) or a custom diameter, such as for heat-set inserts; 2 to 6 mm deep |
| Compartments | Off | 2 to 50 in each direction, equal or custom sizes |
| Position | 0 | Half cells in X and Y, height units in Z |

Custom compartment sizes can be a length, a percentage of the bin, or a percentage of the space
left. Compartments you don't list share the remaining space equally.

Onshape remembers the last values you used, so the dialog may open with those instead of the defaults.

Scoops and label shelves shrink to fit short bins. If there is no room for one, the feature leaves
it out and says so.

## Base options

| Option | Default | Range |
| --- | --- | --- |
| Width and length | 2 cells | 1 to 42 cells of 42 mm |
| Position | 0 | Half cells in X and Y, height units in Z |
| Rounded corners | On | Turn off for plates that sit side by side |
| Magnet holes | Off | 6 x 3 mm magnets by default, 1 to 9 mm diameter, 1 to 5 mm deep |
| Magnet diameter clearance | 0.1 mm | 0 to 0.5 mm, added to the magnet diameter |
| Filler space | Off | 0 to 42 mm on each side, such as to fill a drawer |
| Solid filler | On | Turn off to save material with pockets; filler narrower than 10 mm is always solid |
| Split to fit bed | Off | Divides the base into pieces for a bed of 100 to 2000 mm each way, 250 mm by default |

**Large bases:** with "Split to fit bed", the base becomes the fewest pieces that fit, as equal in size as
possible. Each piece is a part of its own, in its final position. Enter the usable size of the bed, with room
for a brim. The pieces have no joints: a drawer or bins that span two pieces hold them together.

The plate is 4.6 mm high and open at the bottom. Magnets add their depth plus 1 mm below it. They go in
from the top, and a smaller hole underneath lets you push them out again.

A bin and a base with the same position line up in Onshape: bins rest at Z = 0, and magnet holders reach
below it.

## Tests

The tests run the features outside Onshape and rebuild the result with
[CadQuery](https://github.com/CadQuery/cadquery) to measure it. They need Node.js and a Python
version that CadQuery supports, such as 3.12.

```sh
python3.12 -m venv .venv
.venv/bin/pip install -r tests/requirements.txt
.venv/bin/python tests/run.py          # all cases, one to two minutes
.venv/bin/python tests/run.py BASE     # only cases with BASE in the name
```

They check geometry, not FeatureScript syntax, so also commit the code in Onshape after a change.

## User guide

The PDF is made from [docs/source/guide.html](docs/source/guide.html). After a change to the text, build it
again with a Chromium-based browser (Microsoft Edge on a Mac, unless you set `BROWSER`):

```sh
docs/source/build.sh
```

After a change to the shape of the parts, first render the pictures again, with the Python environment of
the tests:

```sh
.venv/bin/python docs/source/render-images.py
```

## Credits

Gridfinity was created by [Zack Freedman](https://www.youtube.com/@ZackFreedman).

## License

[MIT](LICENSE)
