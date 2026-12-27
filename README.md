# Gridfinity Bin Mk2

> [!WARNING]
> **Work in progress.** Options and defaults may still change, and updating can alter bins you have
> already made. Print one small bin and check the fit before you print a batch.

An Onshape custom feature that generates [Gridfinity](https://gridfinity.xyz) bins, with fractional
heights and adjustable wall thickness. A 3.5U bin is as easy as a 3U one.

It makes bins only. Use any standard Gridfinity base generator for the baseplates.

## Install

1. In an Onshape document, create a Feature Studio.
2. Replace its contents with [gridfinity-bin-mk2.fs](gridfinity-bin-mk2.fs).
3. Set up or remove the icon as described below. The code won't work in your document until you do.
4. Commit, then add **Gridfinity Bin Mk2** to your toolbar as a custom feature.

### Icon

<img src="imgAssets/bin-icon.svg" width="64" height="64" alt="Gridfinity bin icon">

The `BinIcon::import` line near the top of the code contains IDs that only work in the author's Onshape
document.

**To use the icon:**

1. Import [bin-icon.svg](imgAssets/bin-icon.svg) into the same Onshape document. It becomes its own tab.
2. In the Feature Studio, delete the `BinIcon::import` line. With the cursor in its place, use the import
   button to select the icon's tab. Onshape inserts an `import(...)` line.
3. Put `BinIcon::` in front of that line, so it reads `BinIcon::import(...)`.

**To go without it:** delete the `BinIcon::import` line and the `"Icon" : BinIcon::BLOB_DATA,` line just
above the feature. Onshape then shows its generic icon.

Do the same again when you paste in a newer version, or keep your own `BinIcon::import` line.

## Options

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

## Tests

The tests run the feature outside Onshape and rebuild the result with
[CadQuery](https://github.com/CadQuery/cadquery) to measure it. They need Node.js and a Python
version that CadQuery supports, such as 3.12.

```sh
python3.12 -m venv .venv
.venv/bin/pip install -r tests/requirements.txt
.venv/bin/python tests/run.py          # all cases, about a minute
.venv/bin/python tests/run.py LIGHT    # only cases with LIGHT in the name
```

They check geometry, not FeatureScript syntax, so also commit the code in Onshape after a change.

## Credits

Gridfinity was created by [Zack Freedman](https://www.youtube.com/@ZackFreedman).

## License

[MIT](LICENSE)
