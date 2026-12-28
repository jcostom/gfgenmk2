FeatureScript 3149;
import(path : "onshape/std/common.fs", version : "3149.0");

// Shared code: gfmk2-common.fs, in its own Feature Studio. This ID, like the one of the icon below,
// only works in the author's Onshape document. See the README.
import(path : "66ab25acc02a6af7d9670732", version : "1166b06b1fe5ad91cef24f86");

// Toolbar icon: imgAssets/base-icon.svg, uploaded as a tab.
BaseIcon::import(path : "39976a5fcd205e4265315f19", version : "81380b1d5f1dbeb56afdd792");

// Gridfinity Base Mk2
//
// How the base is built:
//   1. plate = a block covering all grid cells and the filler space, in several pieces if it has to fit
//      a smaller print bed. The pieces meet between grid cells.
//   2. one pocket per grid cell, shaped to take the foot of a bin, is cut out of the plate
//   3. filler space gets pockets too, unless it is solid
//   4. with magnets, the plate continues below the pockets to hold them
//
// All lengths inside the code are plain numbers in millimeters. Units are attached where geometry
// is created. The center of the first grid cell sits on the origin, and bins rest at Z = 0, so a bin
// and a base with the same position fit together. Magnet holders reach below Z = 0.

// ---------- Gridfinity dimensions (mm) ----------

const CORNER_RADIUS = 4;    // corners of a grid cell

// Pocket, from the bottom: 45 degree chamfer, vertical band, 45 degree chamfer up to the cell edge
const POCKET_CHAMFER = 0.7;
const POCKET_BAND_TOP = 2.5;
const POCKET_BAND_INSET = 2.15;

// The pockets would meet in a knife edge at 4.65 mm. Stopping just below leaves a narrow flat ridge.
const PLATE_TOP = 4.6;

const MAGNET_FLOOR = 1;     // below the magnets
const MAGNET_WALL = 1.8;    // around the magnets
const MIN_FILLER_POCKET = 10; // narrower filler space is always solid

const CELL_COUNT_BOUNDS = { (unitless) : [1, 2, 42] } as IntegerBoundSpec;
const BED_BOUNDS = { (millimeter) : [100, 250, 2000] } as LengthBoundSpec;
const FILLER_BOUNDS = { (millimeter) : [0, 0, 42] } as LengthBoundSpec;

// ---------- Feature ----------

annotation {
        "Feature Type Name" : "Gridfinity Base Mk2",
        "Feature Type Description" : "Gridfinity baseplate with optional magnets and filler space",
        "Icon" : BaseIcon::BLOB_DATA,
        "Feature Name Template" : "#baseName"
    }
export const gridfinityBaseMk2 = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Group Name" : "Size", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Width (cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.cellsX, CELL_COUNT_BOUNDS);

            annotation { "Name" : "Length (cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.cellsY, CELL_COUNT_BOUNDS);
        }

        annotation { "Group Name" : "Position", "Collapsed By Default" : true }
        {
            annotation { "Name" : "X offset (half cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.offsetX, HALF_CELL_OFFSET_BOUNDS);

            annotation { "Name" : "Y offset (half cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.offsetY, HALF_CELL_OFFSET_BOUNDS);

            annotation { "Name" : "Z offset (units)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isReal(definition.offsetZ, HEIGHT_OFFSET_BOUNDS);
        }

        annotation { "Name" : "Rounded corners", "Default" : true, "Description" : "Turn off for square corners, such as for plates that sit side by side.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
        definition.hasRoundedCorners is boolean;

        annotation { "Name" : "Magnet holes", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
        definition.hasMagnets is boolean;

        if (definition.hasMagnets)
        {
            annotation { "Group Name" : "Magnet holes", "Collapsed By Default" : false, "Driving Parameter" : "hasMagnets" }
            {
                annotation { "Name" : "Magnet diameter", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.magnetDiameter, MAGNET_DIAMETER_BOUNDS);

                annotation { "Name" : "Diameter clearance", "Description" : "Added to the magnet diameter to get the hole diameter.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.magnetClearance, MAGNET_CLEARANCE_BOUNDS);

                annotation { "Name" : "Magnet hole depth", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.magnetDepth, MAGNET_DEPTH_BOUNDS);
            }
        }

        annotation { "Name" : "Filler space", "Description" : "Extra space around the grid, such as to fill a drawer.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
        definition.hasFiller is boolean;

        if (definition.hasFiller)
        {
            annotation { "Group Name" : "Filler space", "Collapsed By Default" : false, "Driving Parameter" : "hasFiller" }
            {
                annotation { "Name" : "Left", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.fillerLeft, FILLER_BOUNDS);

                annotation { "Name" : "Right", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.fillerRight, FILLER_BOUNDS);

                annotation { "Name" : "Front", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.fillerFront, FILLER_BOUNDS);

                annotation { "Name" : "Back", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.fillerBack, FILLER_BOUNDS);

                annotation { "Name" : "Solid filler", "Default" : true, "Description" : "Turn off to save material with pockets. Filler narrower than 10 mm is always solid.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                definition.hasSolidFiller is boolean;
            }
        }

        annotation { "Name" : "Split to fit bed", "Description" : "Divides a large base into pieces that fit on the print bed.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
        definition.hasSplit is boolean;

        if (definition.hasSplit)
        {
            annotation { "Group Name" : "Split to fit bed", "Collapsed By Default" : false, "Driving Parameter" : "hasSplit" }
            {
                annotation { "Name" : "Bed width", "Description" : "The usable size. Leave room for a brim and for areas the printer cannot reach.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.bedX, BED_BOUNDS);

                annotation { "Name" : "Bed length", "Description" : "The usable size. Leave room for a brim and for areas the printer cannot reach.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.bedY, BED_BOUNDS);
            }
        }
    }
    {
        const spec = planBase(definition);

        const pieceCount = size(spec.piecesX) * size(spec.piecesY);
        const baseName = "Base " ~ definition.cellsX ~ "x" ~ definition.cellsY ~ (definition.hasMagnets ? " magnetic" : "");
        setFeatureComputedParameter(context, id, { "name" : "baseName", "value" : baseName ~ (pieceCount > 1 ? ", " ~ pieceCount ~ " pieces" : "") });

        const plates = createPlates(context, id + "plate", spec);
        const base = qUnion(mapArray(plates, plate => plate.body));
        subtractBodies(context, id + "cutPockets", base, createPockets(context, id + "pockets", spec));
        if (spec.hasMagnets)
        {
            subtractBodies(context, id + "cutMagnets", base, createMagnetHoles(context, id + "magnets", spec));
        }

        moveToPosition(context, id + "position", base, definition);

        // Pieces are numbered from left to right, then from front to back
        for (var i = 0; i < pieceCount; i += 1)
        {
            const pieceName = pieceCount > 1 ? ", piece " ~ (i + 1) ~ " of " ~ pieceCount ~ " (" ~ plates[i].size ~ ")" : "";
            setProperty(context, { "entities" : plates[i].body, "propertyType" : PropertyType.NAME, "value" : baseName ~ pieceName });
        }
    });

// ---------- Planning: numbers only, no geometry ----------

function planBase(definition is map) returns map
{
    const hasFiller = definition.hasFiller;
    const left = hasFiller ? definition.fillerLeft / millimeter : 0;
    const right = hasFiller ? definition.fillerRight / millimeter : 0;
    const front = hasFiller ? definition.fillerFront / millimeter : 0;
    const back = hasFiller ? definition.fillerBack / millimeter : 0;
    const hasFillerPockets = hasFiller && !definition.hasSolidFiller;

    const hasMagnets = definition.hasMagnets;
    const magnetDepth = hasMagnets ? definition.magnetDepth / millimeter : 0;
    const magnetRadius = hasMagnets ? (definition.magnetDiameter + definition.magnetClearance) / millimeter / 2 : 0;

    return {
            "piecesX" : planPieces(definition.cellsX, left, right, definition.hasSplit ? definition.bedX / millimeter : undefined, "bedX"),
            "piecesY" : planPieces(definition.cellsY, front, back, definition.hasSplit ? definition.bedY / millimeter : undefined, "bedY"),
            "cellsX" : definition.cellsX,
            "cellsY" : definition.cellsY,
            "columns" : hasFillerPockets ? planPockets(definition.cellsX, left, right) : planPockets(definition.cellsX, 0, 0),
            "rows" : hasFillerPockets ? planPockets(definition.cellsY, front, back) : planPockets(definition.cellsY, 0, 0),
            "hasRoundedCorners" : definition.hasRoundedCorners,
            "hasMagnets" : hasMagnets,
            "magnetDepth" : magnetDepth,
            "magnetRadius" : magnetRadius,
            "bottom" : hasMagnets ? -(magnetDepth + MAGNET_FLOOR) : 0
        };
}

// Splits one axis into the fewest pieces that fit the bed, as equal in length as possible. Filler
// space belongs to the first and last piece. Without a bed size, there is one piece.
function planPieces(cells is number, fillerBefore is number, fillerAfter is number, bed, parameterName is string) returns array
{
    for (var count = 1; count <= cells; count += 1)
    {
        // Start with one cell per piece, then give each remaining cell to the shortest piece
        var lengths = makeArray(count, CELL);
        lengths[0] += fillerBefore;
        lengths[count - 1] += fillerAfter;
        var cellCounts = makeArray(count, 1);
        for (var i = count; i < cells; i += 1)
        {
            var shortest = 0;
            for (var k = 1; k < count; k += 1)
            {
                if (lengths[k] < lengths[shortest])
                {
                    shortest = k;
                }
            }
            lengths[shortest] += CELL;
            cellCounts[shortest] += 1;
        }

        if (bed == undefined || max(lengths) <= bed)
        {
            var pieces = [];
            var position = -CELL / 2 - fillerBefore;
            for (var k = 0; k < count; k += 1)
            {
                pieces = append(pieces, { "start" : position, "end" : position + lengths[k], "cells" : cellCounts[k] });
                position += lengths[k];
            }
            return pieces;
        }
    }
    throw regenError("The filler space does not fit on the bed. Use less filler space or a larger bed.", [parameterName]);
}

// The pockets along one axis: all grid cells, plus the filler space on either side if it is wide
// enough. Each entry gives the start and end of its first pocket, and how many there are.
function planPockets(cells is number, fillerBefore is number, fillerAfter is number) returns array
{
    const gridStart = -CELL / 2;
    const gridEnd = gridStart + cells * CELL;
    var pockets = [{ "start" : gridStart, "end" : gridStart + CELL, "count" : cells, "isCell" : true }];
    if (fillerBefore >= MIN_FILLER_POCKET)
    {
        pockets = append(pockets, { "start" : gridStart - fillerBefore, "end" : gridStart, "count" : 1, "isCell" : false });
    }
    if (fillerAfter >= MIN_FILLER_POCKET)
    {
        pockets = append(pockets, { "start" : gridEnd, "end" : gridEnd + fillerAfter, "count" : 1, "isCell" : false });
    }
    return pockets;
}

// ---------- Building ----------

// The plate before anything is cut out of it, as one body per piece. Only the outer corners of the
// whole base are rounded.
function createPlates(context is Context, id is Id, spec is map) returns array
{
    const lastX = size(spec.piecesX) - 1;
    const lastY = size(spec.piecesY) - 1;
    const outer = spec.hasRoundedCorners ? CORNER_RADIUS : 0;
    var plates = [];
    for (var j = 0; j <= lastY; j += 1)
    {
        for (var i = 0; i <= lastX; i += 1)
        {
            const x = spec.piecesX[i];
            const y = spec.piecesY[j];
            const plateId = id + ("piece_" ~ i ~ "_" ~ j);
            const sketchId = plateId + "sketch";
            const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(spec.bottom) });
            sketchOutline(sketch, "", x.start, y.start, x.end, y.end, {
                        "frontLeft" : i == 0 && j == 0 ? outer : 0,
                        "frontRight" : i == lastX && j == 0 ? outer : 0,
                        "backRight" : i == lastX && j == lastY ? outer : 0,
                        "backLeft" : i == 0 && j == lastY ? outer : 0
                    });
            skSolve(sketch);
            const body = extrudeSketch(context, plateId + "extrude", sketchId, vector(0, 0, 1), PLATE_TOP - spec.bottom);
            deleteSketch(context, plateId + "cleanUp", sketchId);
            plates = append(plates, { "body" : body, "size" : x.cells ~ "x" ~ y.cells });
        }
    }
    return plates;
}

// The empty space for the feet of the bins, and in the filler space unless that is solid
function createPockets(context is Context, id is Id, spec is map) returns Query
{
    var pockets = [];
    for (var i = 0; i < size(spec.columns); i += 1)
    {
        for (var j = 0; j < size(spec.rows); j += 1)
        {
            const column = spec.columns[i];
            const row = spec.rows[j];
            const pocketId = id + ("pocket_" ~ i ~ "_" ~ j);
            const outline = { "x0" : column.start, "y0" : row.start, "x1" : column.end, "y1" : row.end };
            const pocket = createPocket(context, pocketId, spec, outline, spec.hasMagnets && column.isCell && row.isCell);
            const copies = repeatOverCells(context, pocketId + "copies", { "cellsX" : column.count, "cellsY" : row.count }, pocket);
            pockets = concatenateArrays([pockets, [pocket, copies]]);
        }
    }
    return qUnion(pockets);
}

// A single pocket, open at the bottom. Magnet holders are left standing in its corners.
function createPocket(context is Context, id is Id, spec is map, outline is map, hasHolders is boolean) returns Query
{
    const openingInset = POCKET_BAND_INSET + POCKET_CHAMFER;
    const opening = createBlock(context, id + "opening", outline, openingInset, CORNER_RADIUS - openingInset, spec.bottom - 1, 0.5, 0, 0);
    if (hasHolders)
    {
        subtractBodies(context, id + "cutHolders", opening, createMagnetHolders(context, id + "holders", spec));
    }

    const lower = createBlock(context, id + "lower", outline, POCKET_BAND_INSET, CORNER_RADIUS - POCKET_BAND_INSET,
        0, POCKET_BAND_TOP + 0.5, POCKET_CHAMFER, 0);
    const upper = createBlock(context, id + "upper", outline, 0, CORNER_RADIUS,
        POCKET_BAND_TOP, PLATE_TOP + 1, POCKET_BAND_INSET, 0);
    uniteBodies(context, id + "unite", qUnion([lower, upper, opening]));
    return lower;
}

// Four blocks in the corners of the first cell, each rounded around its magnet
function createMagnetHolders(context is Context, id is Id, spec is map) returns Query
{
    const holderRadius = spec.magnetRadius + MAGNET_WALL;
    const near = HOLE_INSET - holderRadius;
    const far = CELL / 2;
    const small = 1; // corners inside the frame, where the radius does not matter
    const z0 = spec.bottom - 2;

    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(z0) });
    sketchOutline(sketch, "frontLeft_", -far, -far, -near, -near, { "frontLeft" : small, "frontRight" : small, "backRight" : holderRadius, "backLeft" : small });
    sketchOutline(sketch, "frontRight_", near, -far, far, -near, { "frontLeft" : small, "frontRight" : small, "backRight" : small, "backLeft" : holderRadius });
    sketchOutline(sketch, "backRight_", near, near, far, far, { "frontLeft" : holderRadius, "frontRight" : small, "backRight" : small, "backLeft" : small });
    sketchOutline(sketch, "backLeft_", -far, near, -near, far, { "frontLeft" : small, "frontRight" : holderRadius, "backRight" : small, "backLeft" : small });
    skSolve(sketch);
    const holders = extrudeSketch(context, id + "extrude", sketchId, vector(0, 0, 1), -z0);
    deleteSketch(context, id + "cleanUp", sketchId);
    return holders;
}

// Magnets go in from the top. A smaller hole through the floor allows them to be pushed out again.
function createMagnetHoles(context is Context, id is Id, spec is map) returns Query
{
    const magnets = createPins(context, id + "magnets", spec, spec.magnetRadius, -spec.magnetDepth, 0.5);
    const pushHoles = createPins(context, id + "pushHoles", spec, spec.magnetRadius / 2, spec.bottom - 1, -spec.magnetDepth / 2);
    return qUnion([magnets, pushHoles]);
}
