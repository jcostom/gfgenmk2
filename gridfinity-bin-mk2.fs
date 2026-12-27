FeatureScript 3149;
import(path : "onshape/std/common.fs", version : "3149.0");

// Toolbar icon: imgAssets/bin-icon.svg, uploaded as a tab. These IDs only work in the author's Onshape
// document. In any other document, replace them or remove the icon, as the README explains.
BinIcon::import(path : "522a124c973b4021b29d6bbf", version : "6a18a4caaf05e858d2acbee0");

// Gridfinity Bin Mk2
//
// Heights may be fractional (3.5 = 24.5 mm) and the outer walls and dividers each have their own thickness.
//
// How the bin is built:
//   1. solid  = one foot per grid cell + a rounded block
//   2. cavity = the empty space inside the bin, built as its own solid
//   3. dividers, label shelves and scoops are cut out of the cavity
//   4. solid - cavity = the bin
// Because interior features only ever shrink the cavity, they cannot poke through a wall or the
// floor, whatever the height or wall thickness.
//
// All lengths inside the code are plain numbers in millimeters. Units are attached where geometry
// is created. The center of the first grid cell sits on the origin, and Z = 0 is the underside.

// ---------- Gridfinity dimensions (mm) ----------

const CELL = 42;            // grid pitch
const UNIT_HEIGHT = 7;      // one height unit (1U)
const GAP = 0.25;           // clearance between the bin and the edge of its grid cell
const CORNER_RADIUS = 3.75; // outer vertical corners

// Foot, from the underside: 45 degree chamfer, vertical band, 45 degree chamfer
const FOOT_CHAMFER = 0.8;
const FOOT_BAND_TOP = 2.6;
const FOOT_TOP = 4.75;
const FOOT_BAND_INSET = 2.15;

// Stacking lip, measured from the nominal height: vertical band, then 45 degrees out to the rim.
// It does not depend on the wall thickness, so every bin stacks.
const LIP_INSET = 1.9;
const LIP_BAND_HEIGHT = 2.5;

const HOLE_INSET = 13;      // magnet and screw holes, from the center of the cell
const MAX_SCOOP_RADIUS = 21;
const MIN_FEATURE = 1;      // smallest compartment, label shelf or scoop worth creating
const MIN_POCKET_DEPTH = 0.1; // shallower bins stay solid above the floor
const CORNER_RATIO = 1.2;   // compartment corners are this much rounder than the inside fillet, so the floor fillet can follow them
const HEIGHT_DECIMALS = 2;  // heights are rounded to 0.01 units (0.07 mm), finer than a printed layer

const HEIGHT_BOUNDS = { (unitless) : [1, 3, 100] } as RealBoundSpec;
const WALL_BOUNDS = { (millimeter) : [0.8, 1.2, 4] } as LengthBoundSpec;
const DIVIDER_BOUNDS = { (millimeter) : [0.4, 0.8, 4] } as LengthBoundSpec;
const INSIDE_FILLET_BOUNDS = { (millimeter) : [0, 0.6, 2] } as LengthBoundSpec;
const CELL_COUNT_BOUNDS = { (unitless) : [1, 1, 42] } as IntegerBoundSpec;
const HALF_CELL_OFFSET_BOUNDS = { (unitless) : [-100, 0, 100] } as IntegerBoundSpec;
const HEIGHT_OFFSET_BOUNDS = { (unitless) : [-100, 0, 100] } as RealBoundSpec;
const COMPARTMENT_COUNT_BOUNDS = { (unitless) : [2, 2, 50] } as IntegerBoundSpec;
const PERCENT_BOUNDS = { (unitless) : [1, 50, 100] } as RealBoundSpec;
const COMPARTMENT_SIZE_BOUNDS = { (millimeter) : [1, 30, 1800] } as LengthBoundSpec;
const LABEL_DEPTH_BOUNDS = { (millimeter) : [3, 6, 25] } as LengthBoundSpec;
const LABEL_DROP_BOUNDS = { (millimeter) : [0, 0, 10] } as LengthBoundSpec;
// Magnet and screw holes can be up to 9.5 mm wide, clearance included. Anything wider would break through the edge of the foot.
const MAGNET_DIAMETER_BOUNDS = { (millimeter) : [1, 6, 9] } as LengthBoundSpec;
const MAGNET_CLEARANCE_BOUNDS = { (millimeter) : [0, 0.1, 0.5] } as LengthBoundSpec;
const MAGNET_DEPTH_BOUNDS = { (millimeter) : [1, 3, 5] } as LengthBoundSpec;
const SCREW_DIAMETER_BOUNDS = { (millimeter) : [2, 3, 9.5] } as LengthBoundSpec;
const SCREW_DEPTH_BOUNDS = { (millimeter) : [2, 4.75, 6] } as LengthBoundSpec; // leaves at least 1 mm of floor

// ---------- Options ----------

export enum BinStyle
{
    annotation { "Name" : "Classic" }
    CLASSIC,
    annotation { "Name" : "Light" }
    LIGHT,
    annotation { "Name" : "Solid" }
    SOLID
}

export enum ScrewSize
{
    annotation { "Name" : "M3" }
    M3,
    annotation { "Name" : "M4" }
    M4,
    annotation { "Name" : "M5" }
    M5,
    annotation { "Name" : "Custom" }
    CUSTOM
}

export enum CompartmentSizing
{
    annotation { "Name" : "% of bin" }
    PERCENT_OF_BIN,
    annotation { "Name" : "% of space left" }
    PERCENT_OF_REST,
    annotation { "Name" : "Length" }
    FIXED
}

// ---------- Feature ----------

annotation {
        "Feature Type Name" : "Gridfinity Bin Mk2",
        "Feature Type Description" : "Gridfinity bin with fractional unit heights and adjustable wall thickness",
        "Icon" : BinIcon::BLOB_DATA,
        "Feature Name Template" : "#binName"
    }
export const gridfinityBinMk2 = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Style", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE, UIHint.HORIZONTAL_ENUM] }
        definition.style is BinStyle;

        annotation { "Group Name" : "Size", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Width (cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.cellsX, CELL_COUNT_BOUNDS);

            annotation { "Name" : "Length (cells)", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isInteger(definition.cellsY, CELL_COUNT_BOUNDS);

            annotation { "Name" : "Height (units)", "Description" : "One unit is 7 mm. Fractions such as 3.5 are allowed, rounded to 2 decimal places.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            isReal(definition.heightUnits, HEIGHT_BOUNDS);

            if (definition.style != BinStyle.SOLID)
            {
                annotation { "Name" : "Wall thickness", "Description" : "Outer walls, and the floor of Light bins.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.wallThickness, WALL_BOUNDS);
            }

            if (definition.style == BinStyle.CLASSIC)
            {
                annotation { "Name" : "Inside fillet", "Description" : "Rounds the joints between the floor, walls and dividers to strengthen them. 0 turns it off.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.insideFillet, INSIDE_FILLET_BOUNDS);
            }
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

        annotation { "Name" : "Stacking lip", "Default" : true, "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
        definition.hasLip is boolean;

        if (definition.style == BinStyle.CLASSIC)
        {
            annotation { "Name" : "Scoop", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            definition.hasScoop is boolean;
        }

        if (definition.style != BinStyle.SOLID)
        {
            annotation { "Name" : "Label shelf", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            definition.hasLabel is boolean;

            if (definition.hasLabel)
            {
                annotation { "Group Name" : "Label shelf", "Collapsed By Default" : false, "Driving Parameter" : "hasLabel" }
                {
                    annotation { "Name" : "Shelf depth", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    isLength(definition.labelDepth, LABEL_DEPTH_BOUNDS);

                    annotation { "Name" : "Distance below top", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    isLength(definition.labelDrop, LABEL_DROP_BOUNDS);
                }
            }
        }

        if (definition.style != BinStyle.LIGHT)
        {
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

            annotation { "Name" : "Screw holes", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            definition.hasScrews is boolean;

            if (definition.hasScrews)
            {
                annotation { "Group Name" : "Screw holes", "Collapsed By Default" : false, "Driving Parameter" : "hasScrews" }
                {
                    annotation { "Name" : "Screw size", "Description" : "M3 to M5 holes are slightly undersized so the screw cuts its own thread. Use Custom for heat-set inserts.", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    definition.screwSize is ScrewSize;

                    if (definition.screwSize == ScrewSize.CUSTOM)
                    {
                        annotation { "Name" : "Screw hole diameter", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                        isLength(definition.screwDiameter, SCREW_DIAMETER_BOUNDS);
                    }

                    annotation { "Name" : "Screw hole depth", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    isLength(definition.screwDepth, SCREW_DEPTH_BOUNDS);
                }
            }
        }

        if (definition.style != BinStyle.SOLID)
        {
            annotation { "Name" : "Divide width", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            definition.divideX is boolean;

            if (definition.divideX)
            {
                annotation { "Group Name" : "Divide width", "Collapsed By Default" : false, "Driving Parameter" : "divideX" }
                {
                    annotation { "Name" : "Compartments across width", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    isInteger(definition.countX, COMPARTMENT_COUNT_BOUNDS);

                    annotation { "Name" : "Custom widths", "Item name" : "compartment", "Description" : "Sizes from the left. Compartments not listed share the remaining space equally." }
                    definition.sizesX is array;
                    for (var item in definition.sizesX)
                    {
                        annotation { "Name" : "Size by" }
                        item.sizingX is CompartmentSizing;

                        if (item.sizingX == CompartmentSizing.FIXED)
                        {
                            annotation { "Name" : "Width" }
                            isLength(item.lengthX, COMPARTMENT_SIZE_BOUNDS);
                        }
                        else
                        {
                            annotation { "Name" : "Percent" }
                            isReal(item.percentX, PERCENT_BOUNDS);
                        }
                    }
                }
            }

            annotation { "Name" : "Divide length", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
            definition.divideY is boolean;

            if (definition.divideY)
            {
                annotation { "Group Name" : "Divide length", "Collapsed By Default" : false, "Driving Parameter" : "divideY" }
                {
                    annotation { "Name" : "Compartments along length", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                    isInteger(definition.countY, COMPARTMENT_COUNT_BOUNDS);

                    annotation { "Name" : "Custom lengths", "Item name" : "compartment", "Description" : "Sizes from the front. Compartments not listed share the remaining space equally." }
                    definition.sizesY is array;
                    for (var item in definition.sizesY)
                    {
                        annotation { "Name" : "Size by" }
                        item.sizingY is CompartmentSizing;

                        if (item.sizingY == CompartmentSizing.FIXED)
                        {
                            annotation { "Name" : "Length" }
                            isLength(item.lengthY, COMPARTMENT_SIZE_BOUNDS);
                        }
                        else
                        {
                            annotation { "Name" : "Percent" }
                            isReal(item.percentY, PERCENT_BOUNDS);
                        }
                    }

                    if (definition.hasLabel)
                    {
                        annotation { "Name" : "Label shelf in every row", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                        definition.labelEveryRow is boolean;
                    }

                    if (definition.style == BinStyle.CLASSIC && definition.hasScoop)
                    {
                        annotation { "Name" : "Scoop in every row", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                        definition.scoopEveryRow is boolean;
                    }
                }
            }

            if (definition.divideX || definition.divideY)
            {
                annotation { "Name" : "Divider thickness", "UIHint" : [UIHint.REMEMBER_PREVIOUS_VALUE] }
                isLength(definition.dividerThickness, DIVIDER_BOUNDS);
            }
        }
    }
    {
        const spec = planBin(definition);

        const binName = binDescription(definition, spec);
        setFeatureComputedParameter(context, id, { "name" : "binName", "value" : binName });

        const bin = createSolid(context, id + "solid", spec);

        const cavity = createCavity(context, id + "cavity", spec);
        if (size(cavity) > 0)
        {
            cutInteriorFeatures(context, id + "interior", spec, cavity);
            subtractBodies(context, id + "hollow", bin, qUnion(cavity));
        }

        cutHoles(context, id + "holes", definition, spec, bin);

        opTransform(context, id + "position", {
                    "bodies" : bin,
                    "transform" : transform(vector(
                                definition.offsetX * CELL / 2 * millimeter,
                                definition.offsetY * CELL / 2 * millimeter,
                                roundToPrecision(definition.offsetZ, HEIGHT_DECIMALS) * UNIT_HEIGHT * millimeter))
                });

        setProperty(context, { "entities" : bin, "propertyType" : PropertyType.NAME, "value" : binName });

        if (spec.notes != "")
        {
            reportFeatureInfo(context, id, spec.notes);
        }
    });

// ---------- Planning: numbers only, no geometry ----------

function planBin(definition is map) returns map
{
    const halfCell = CELL / 2 - GAP;
    const heightUnits = roundToPrecision(definition.heightUnits, HEIGHT_DECIMALS);
    const top = heightUnits * UNIT_HEIGHT;
    const isSolid = definition.style == BinStyle.SOLID;
    const isLight = definition.style == BinStyle.LIGHT;
    const wall = isSolid ? 0 : definition.wallThickness / millimeter;

    const divider = !isSolid && (definition.divideX || definition.divideY) ? definition.dividerThickness / millimeter : wall;

    // Outline of the bin
    const bounds = {
            "x0" : -halfCell,
            "y0" : -halfCell,
            "x1" : (definition.cellsX - 1) * CELL + halfCell,
            "y1" : (definition.cellsY - 1) * CELL + halfCell
        };

    // Light bins are open down into the feet, so their floor between the feet is lower
    const floorZ = isLight ? min(UNIT_HEIGHT, FOOT_TOP + wall) : UNIT_HEIGHT;

    var notes = "";
    var rows = [];
    var columns = [];
    var labels = [];
    var scoops = [];
    var insideFillet = 0;

    if (!isSolid && top - UNIT_HEIGHT > MIN_POCKET_DEPTH)
    {
        columns = divideSpan(bounds.x0 + wall, bounds.x1 - wall, divider,
            definition.divideX ? definition.countX : 1,
            definition.divideX ? readSizes(definition.sizesX, "X") : [], "sizesX");
        rows = divideSpan(bounds.y0 + wall, bounds.y1 - wall, divider,
            definition.divideY ? definition.countY : 1,
            definition.divideY ? readSizes(definition.sizesY, "Y") : [], "sizesY");

        // Depth available above the solid floor, and the height where the wall starts to widen into the lip
        const depth = top - UNIT_HEIGHT;
        const lipSupport = definition.hasLip ? max(LIP_INSET - wall, 0) : 0;

        if (definition.style == BinStyle.CLASSIC)
        {
            // Keep the fillet below the lip support and leave some flat floor in every compartment
            insideFillet = min(definition.insideFillet / millimeter, 0.8 * (depth - lipSupport));
            for (var compartment in concatenateArrays([columns, rows]))
            {
                insideFillet = min(insideFillet, 0.4 * (compartment.end - compartment.start));
            }
            if (insideFillet < 0.1)
            {
                insideFillet = 0;
            }
        }

        if (definition.hasLabel)
        {
            const drop = definition.labelDrop / millimeter;
            const everyRow = definition.divideY && definition.labelEveryRow;
            if (depth - drop < MIN_FEATURE)
            {
                notes = notes ~ "The bin is too shallow for a label shelf. ";
            }
            else
            {
                for (var i = (everyRow ? 0 : size(rows) - 1); i < size(rows); i += 1)
                {
                    labels = append(labels, {
                                "back" : rows[i].end,
                                "top" : top - drop,
                                "depth" : min(definition.labelDepth / millimeter, rows[i].end - rows[i].start)
                            });
                }
            }
        }

        if (definition.style == BinStyle.CLASSIC && definition.hasScoop)
        {
            const everyRow = definition.divideY && definition.scoopEveryRow;
            for (var i = 0; i < (everyRow ? size(rows) : 1); i += 1)
            {
                const radius = min(min(MAX_SCOOP_RADIUS, depth - lipSupport), 0.9 * (rows[i].end - rows[i].start));
                if (radius >= MIN_FEATURE)
                {
                    scoops = append(scoops, { "front" : rows[i].start, "radius" : radius });
                }
            }
            if (size(scoops) == 0)
            {
                notes = notes ~ "The bin is too shallow for a scoop. ";
            }
        }
    }
    else if (!isSolid && (definition.divideX || definition.divideY || definition.hasLabel
                || (definition.style == BinStyle.CLASSIC && definition.hasScoop)))
    {
        notes = "The bin is too shallow for dividers, label shelves and scoops. ";
    }
    else if (definition.style == BinStyle.CLASSIC && top > UNIT_HEIGHT)
    {
        notes = "The bin is too shallow for a pocket. ";
    }

    return {
            "bounds" : bounds,
            "cellsX" : definition.cellsX,
            "cellsY" : definition.cellsY,
            "heightUnits" : heightUnits,
            "top" : top,
            "wall" : wall,
            "divider" : divider,
            "floorZ" : floorZ,
            "insideFillet" : insideFillet,
            "isSolid" : isSolid,
            "isLight" : isLight,
            "hasLip" : definition.hasLip,
            "columns" : columns,
            "rows" : rows,
            "labels" : labels,
            "scoops" : scoops,
            "notes" : notes
        };
}

// Converts the custom size list of one axis ("X" or "Y") to a common form
function readSizes(items is array, axis is string) returns array
{
    var sizes = [];
    for (var item in items)
    {
        const sizing = item["sizing" ~ axis];
        const amount = sizing == CompartmentSizing.FIXED ? item["length" ~ axis] / millimeter : item["percent" ~ axis] / 100;
        sizes = append(sizes, { "sizing" : sizing, "amount" : amount });
    }
    return sizes;
}

// Splits the space between two walls into compartments. Percentages refer to usable space, without
// the dividers, so two compartments of 50% are equal. Returns the start and end of each compartment.
function divideSpan(spanStart is number, spanEnd is number, divider is number, count is number, sizes is array, parameterName is string) returns array
{
    if (size(sizes) >= count)
    {
        throw regenError("List at least one size fewer than the number of compartments. The last one takes the space left.", [parameterName]);
    }

    const usable = spanEnd - spanStart - (count - 1) * divider;
    var left = usable;
    var compartments = [];
    var position = spanStart;
    for (var i = 0; i < count; i += 1)
    {
        var opening = 0;
        if (i < size(sizes))
        {
            if (sizes[i].sizing == CompartmentSizing.FIXED)
            {
                opening = sizes[i].amount;
            }
            else if (sizes[i].sizing == CompartmentSizing.PERCENT_OF_BIN)
            {
                opening = sizes[i].amount * usable;
            }
            else
            {
                opening = sizes[i].amount * left;
            }
        }
        else
        {
            opening = left / (count - i);
        }

        if (opening < MIN_FEATURE)
        {
            throw regenError("The compartments do not fit. Use fewer or smaller compartments, or thinner dividers.", [parameterName]);
        }
        compartments = append(compartments, { "start" : position, "end" : position + opening });
        position += opening + divider;
        left -= opening;
    }
    return compartments;
}

function binDescription(definition is map, spec is map) returns string
{
    const style = spec.isSolid ? "Solid" : (spec.isLight ? "Light" : "Classic");
    return style ~ " bin " ~ definition.cellsX ~ "x" ~ definition.cellsY ~ "x" ~ spec.heightUnits ~ "U"
        ~ (spec.hasLip ? " stacking" : "")
        ~ (size(spec.labels) > 0 ? " labeled" : "")
        ~ (size(spec.scoops) > 0 ? " scooped" : "")
        ~ (!spec.isLight && definition.hasMagnets ? " magnetic" : "");
}

// ---------- Building ----------

// The bin before it is hollowed out
function createSolid(context is Context, id is Id, spec is map) returns Query
{
    // With a lip the block starts too tall. The cavity then trims it to a clean 45 degree rim.
    const blockTop = spec.hasLip ? spec.top + 6 : spec.top;
    const block = createBlock(context, id + "block", spec.bounds, 0, CORNER_RADIUS, FOOT_TOP, blockTop, 0, 0);

    const cell = firstCell();
    const lower = createBlock(context, id + "footLower", cell, FOOT_BAND_INSET, CORNER_RADIUS - FOOT_BAND_INSET, 0, 3, FOOT_CHAMFER, 0);
    const upper = createBlock(context, id + "footUpper", cell, 0, CORNER_RADIUS, FOOT_BAND_TOP, 5.5, FOOT_TOP - FOOT_BAND_TOP, 0);
    const feet = repeatOverCells(context, id + "feet", spec, qUnion([lower, upper]));

    uniteBodies(context, id + "unite", qUnion([block, lower, upper, feet]));
    return block;
}

// The empty space inside the bin and its lip. Returns the bodies as an array of queries.
function createCavity(context is Context, id is Id, spec is map) returns array
{
    var parts = [];
    const wall = spec.wall;
    const depth = spec.top - spec.floorZ;

    // Where the wall is thinner than the lip, the top of the pocket closes in at 45 degrees to
    // support the lip without an overhang.
    const lipSupport = spec.hasLip && LIP_INSET - wall > 0.02 ? LIP_INSET - wall : 0;
    const hasPocket = !spec.isSolid && depth > lipSupport + MIN_POCKET_DEPTH;

    if (hasPocket)
    {
        const pocketTop = lipSupport > 0 ? spec.top : spec.top + 1;
        const pocketId = id + "pocket";
        parts = append(parts, createBlock(context, pocketId, spec.bounds, wall, pocketRadius(spec),
                    spec.floorZ, pocketTop, 0, lipSupport));
        // In a divided bin the compartments bring their own fillets, see createDividers
        if (spec.insideFillet > 0 && !isDivided(spec))
        {
            opFillet(context, id + "insideFillet", {
                        "entities" : qCapEntity(pocketId + "extrude", CapType.START, EntityType.EDGE),
                        "radius" : spec.insideFillet * millimeter,
                        "tangentPropagation" : true
                    });
        }
    }

    if (spec.hasLip)
    {
        // The band reaches down into the pocket if it is the narrower of the two, but not into the fillet
        const bandStart = !spec.isSolid && lipSupport > 0 && depth > MIN_POCKET_DEPTH ? spec.floorZ + spec.insideFillet : spec.top;
        const bandTop = spec.top + LIP_BAND_HEIGHT;
        parts = append(parts, createBlock(context, id + "lipBand", spec.bounds, LIP_INSET, CORNER_RADIUS - LIP_INSET,
                    bandStart, bandTop + 0.5, 0, 0));
        parts = append(parts, createBlock(context, id + "lipFlare", spec.bounds, -1, CORNER_RADIUS + 1,
                    bandTop, spec.top + 7, LIP_INSET + 1, 0));
    }

    if (spec.isLight)
    {
        // Follow the foot at a distance of one wall thickness, measured square to each surface
        const slopeShift = (sqrt(2) - 1) * wall;
        const upperChamfer = FOOT_TOP - FOOT_BAND_TOP;
        const upperRadius = max(CORNER_RADIUS - wall, upperChamfer + 0.25);
        const lowerRadius = upperRadius - upperChamfer;
        const upperStart = FOOT_BAND_TOP + slopeShift;
        const lowerChamfer = FOOT_CHAMFER + slopeShift - wall;

        const cell = firstCell();
        const lower = createBlock(context, id + "footLower", cell, FOOT_BAND_INSET + wall, lowerRadius,
            wall, upperStart + 0.5, lowerChamfer > 0.05 ? lowerChamfer : 0, 0);
        const upper = createBlock(context, id + "footUpper", cell, wall, upperRadius,
            upperStart, spec.floorZ + 0.2, upperChamfer, 0);
        const others = repeatOverCells(context, id + "feet", spec, qUnion([lower, upper]));
        parts = concatenateArrays([parts, [lower, upper, others]]);
    }

    if (size(parts) > 1)
    {
        uniteBodies(context, id + "unite", qUnion(parts));
    }
    return parts;
}

// Removes dividers, label shelves and scoops from the cavity, which leaves them standing in the bin
function cutInteriorFeatures(context is Context, id is Id, spec is map, cavity is array)
{
    const bounds = spec.bounds;
    const overlap = min(spec.wall, spec.divider) / 2; // how far shelves and scoops reach into the wall or divider behind them
    var tools = [];

    if (isDivided(spec))
    {
        tools = append(tools, createDividers(context, id + "dividers", spec));
    }

    for (var i = 0; i < size(spec.labels); i += 1)
    {
        const label = spec.labels[i];
        const points = [
                [label.back + overlap, label.top],
                [label.back - label.depth, label.top],
                [label.back, label.top - label.depth],
                [label.back + overlap, label.top - label.depth]
            ];
        tools = append(tools, createProfileAlongX(context, id + ("label" ~ i), points, undefined, bounds.x0 - 1, bounds.x1 + 1));
    }

    for (var i = 0; i < size(spec.scoops); i += 1)
    {
        const front = spec.scoops[i].front;
        const radius = spec.scoops[i].radius;
        const near = radius * (1 - sqrt(0.5));
        const points = [
                [front, UNIT_HEIGHT + radius],
                [front - overlap, UNIT_HEIGHT + radius],
                [front - overlap, UNIT_HEIGHT - 1],
                [front + radius, UNIT_HEIGHT - 1],
                [front + radius, UNIT_HEIGHT]
            ];
        // The arc closes the profile from the last point back to the first
        tools = append(tools, createProfileAlongX(context, id + ("scoop" ~ i), points,
                    [front + near, UNIT_HEIGHT + near], bounds.x0 - 1, bounds.x1 + 1));
    }

    if (size(tools) > 0)
    {
        subtractBodies(context, id + "cut", qUnion(cavity), qUnion(tools));
    }
}

function isDivided(spec is map) returns boolean
{
    return size(spec.columns) > 1 || size(spec.rows) > 1;
}

// All dividers, reaching past the outer walls and below the floor
function createDividers(context is Context, id is Id, spec is map) returns Query
{
    const bounds = spec.bounds;
    const columns = spec.columns;
    const rows = spec.rows;

    if (spec.insideFillet == 0)
    {
        var dividers = [];
        for (var i = 1; i < size(columns); i += 1)
        {
            dividers = append(dividers, createBox(context, id + ("x" ~ i),
                        columns[i - 1].end, bounds.y0 - 1, columns[i].start, bounds.y1 + 1, -1, spec.top));
        }
        for (var i = 1; i < size(rows); i += 1)
        {
            dividers = append(dividers, createBox(context, id + ("y" ~ i),
                        bounds.x0 - 1, rows[i - 1].end, bounds.x1 + 1, rows[i].start, -1, spec.top));
        }
        return qUnion(dividers);
    }

    // With fillets, start from a slab and take out every compartment, already rounded. What is
    // left between the compartments are the dividers.
    const slab = createBox(context, id + "slab", bounds.x0 - 1, bounds.y0 - 1, bounds.x1 + 1, bounds.y1 + 1, spec.floorZ - 1, spec.top);

    const corner = CORNER_RATIO * spec.insideFillet;
    const lastColumn = size(columns) - 1;
    const lastRow = size(rows) - 1;
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(spec.floorZ) });
    for (var i = 0; i <= lastColumn; i += 1)
    {
        for (var j = 0; j <= lastRow; j += 1)
        {
            const column = columns[i];
            const row = rows[j];
            // Corners of the bin follow the outer wall, as far as the compartment has room for it
            const room = 0.99 * min(column.end - column.start, row.end - row.start) - corner;
            const outer = min(pocketRadius(spec), room);
            sketchOutline(sketch, "compartment_" ~ i ~ "_" ~ j ~ "_", column.start, row.start, column.end, row.end, {
                        "frontLeft" : i == 0 && j == 0 ? outer : corner,
                        "frontRight" : i == lastColumn && j == 0 ? outer : corner,
                        "backRight" : i == lastColumn && j == lastRow ? outer : corner,
                        "backLeft" : i == 0 && j == lastRow ? outer : corner
                    });
        }
    }
    skSolve(sketch);

    const extrudeId = id + "extrude";
    const compartments = extrudeSketch(context, extrudeId, sketchId, vector(0, 0, 1), spec.top + 1 - spec.floorZ);
    opFillet(context, id + "fillet", {
                "entities" : qCapEntity(extrudeId, CapType.START, EntityType.EDGE),
                "radius" : spec.insideFillet * millimeter,
                "tangentPropagation" : true
            });
    deleteSketch(context, id + "cleanUp", sketchId);
    subtractBodies(context, id + "cut", slab, compartments);
    return slab;
}

// Corner radius of the space inside the outer walls, always larger than the fillet along the floor
function pocketRadius(spec is map) returns number
{
    return max(CORNER_RADIUS - spec.wall, spec.insideFillet + 0.5);
}

// Pilot holes that a machine screw can cut its own thread into. They allow for printed holes
// usually coming out a little smaller than modeled.
function screwHoleDiameter(definition is map) returns ValueWithUnits
{
    if (definition.screwSize == ScrewSize.M3)
    {
        return 2.8 * millimeter;
    }
    if (definition.screwSize == ScrewSize.M4)
    {
        return 3.7 * millimeter;
    }
    if (definition.screwSize == ScrewSize.M5)
    {
        return 4.6 * millimeter;
    }
    return definition.screwDiameter;
}

function cutHoles(context is Context, id is Id, definition is map, spec is map, bin is Query)
{
    if (spec.isLight)
    {
        return;
    }
    var tools = [];
    if (definition.hasMagnets)
    {
        const holeRadius = (definition.magnetDiameter + definition.magnetClearance) / 2;
        tools = append(tools, createPins(context, id + "magnets", spec, holeRadius, definition.magnetDepth));
    }
    if (definition.hasScrews)
    {
        tools = append(tools, createPins(context, id + "screws", spec, screwHoleDiameter(definition) / 2, definition.screwDepth));
    }
    if (size(tools) > 0)
    {
        subtractBodies(context, id + "cut", bin, qUnion(tools));
    }
}

// ---------- Geometry helpers ----------

function firstCell() returns map
{
    const halfCell = CELL / 2 - GAP;
    return { "x0" : -halfCell, "y0" : -halfCell, "x1" : halfCell, "y1" : halfCell };
}

function point2(x is number, y is number) returns Vector
{
    return vector(x * millimeter, y * millimeter);
}

function horizontalPlane(z is number) returns Plane
{
    return plane(vector(0 * millimeter, 0 * millimeter, z * millimeter), vector(0, 0, 1), vector(1, 0, 0));
}

// Extrudes all regions of a solved sketch, deletes the sketch and returns the new bodies
function extrudeSketch(context is Context, id is Id, sketchId is Id, direction is Vector, distance is number) returns Query
{
    opExtrude(context, id, {
                "entities" : qSketchRegion(sketchId),
                "direction" : direction,
                "endBound" : BoundingType.BLIND,
                "endDepth" : distance * millimeter
            });
    return qCreatedBy(id, EntityType.BODY);
}

// Draws a rectangle with rounded corners, each with its own radius
function sketchOutline(sketch is Sketch, prefix is string, x0 is number, y0 is number, x1 is number, y1 is number, radii is map)
{
    const frontLeft = radii.frontLeft;
    const frontRight = radii.frontRight;
    const backRight = radii.backRight;
    const backLeft = radii.backLeft;
    const near = 1 - sqrt(0.5); // times the radius: from the square corner to the middle of the arc

    skLineSegment(sketch, prefix ~ "front", { "start" : point2(x0 + frontLeft, y0), "end" : point2(x1 - frontRight, y0) });
    skArc(sketch, prefix ~ "frontRightCorner", { "start" : point2(x1 - frontRight, y0), "mid" : point2(x1 - near * frontRight, y0 + near * frontRight), "end" : point2(x1, y0 + frontRight) });
    skLineSegment(sketch, prefix ~ "right", { "start" : point2(x1, y0 + frontRight), "end" : point2(x1, y1 - backRight) });
    skArc(sketch, prefix ~ "backRightCorner", { "start" : point2(x1, y1 - backRight), "mid" : point2(x1 - near * backRight, y1 - near * backRight), "end" : point2(x1 - backRight, y1) });
    skLineSegment(sketch, prefix ~ "back", { "start" : point2(x1 - backRight, y1), "end" : point2(x0 + backLeft, y1) });
    skArc(sketch, prefix ~ "backLeftCorner", { "start" : point2(x0 + backLeft, y1), "mid" : point2(x0 + near * backLeft, y1 - near * backLeft), "end" : point2(x0, y1 - backLeft) });
    skLineSegment(sketch, prefix ~ "left", { "start" : point2(x0, y1 - backLeft), "end" : point2(x0, y0 + frontLeft) });
    skArc(sketch, prefix ~ "frontLeftCorner", { "start" : point2(x0, y0 + frontLeft), "mid" : point2(x0 + near * frontLeft, y0 + near * frontLeft), "end" : point2(x0 + frontLeft, y0) });
}

// A vertical block with rounded corners. The outline is the box shrunk by the inset on every side.
// The bottom and top edges can have 45 degree chamfers.
function createBlock(context is Context, id is Id, bounds is map, inset is number, radius is number, z0 is number, z1 is number,
    bottomChamfer is number, topChamfer is number) returns Query
{
    const x0 = bounds.x0 + inset;
    const y0 = bounds.y0 + inset;
    const x1 = bounds.x1 - inset;
    const y1 = bounds.y1 - inset;

    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(z0) });
    sketchOutline(sketch, "", x0, y0, x1, y1, { "frontLeft" : radius, "frontRight" : radius, "backRight" : radius, "backLeft" : radius });
    skSolve(sketch);

    const extrudeId = id + "extrude";
    const body = extrudeSketch(context, extrudeId, sketchId, vector(0, 0, 1), z1 - z0);

    if (bottomChamfer > 0)
    {
        chamferEdges(context, id + "bottomChamfer", qCapEntity(extrudeId, CapType.START, EntityType.EDGE), bottomChamfer);
    }
    if (topChamfer > 0)
    {
        chamferEdges(context, id + "topChamfer", qCapEntity(extrudeId, CapType.END, EntityType.EDGE), topChamfer);
    }
    deleteSketch(context, id + "cleanUp", sketchId);
    return body;
}

function createBox(context is Context, id is Id, x0 is number, y0 is number, x1 is number, y1 is number, z0 is number, z1 is number) returns Query
{
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(z0) });
    skRectangle(sketch, "outline", { "firstCorner" : point2(x0, y0), "secondCorner" : point2(x1, y1) });
    skSolve(sketch);
    const body = extrudeSketch(context, id + "extrude", sketchId, vector(0, 0, 1), z1 - z0);
    deleteSketch(context, id + "cleanUp", sketchId);
    return body;
}

// Extrudes a closed profile of [y, z] points along X. The segment from the last point to the first
// is a line, or an arc through arcMiddle if that is given.
function createProfileAlongX(context is Context, id is Id, points is array, arcMiddle, x0 is number, x1 is number) returns Query
{
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, {
                "sketchPlane" : plane(vector(x0 * millimeter, 0 * millimeter, 0 * millimeter), vector(1, 0, 0), vector(0, 1, 0))
            });
    const last = size(points) - 1;
    for (var i = 0; i < last; i += 1)
    {
        skLineSegment(sketch, "line" ~ i, {
                    "start" : point2(points[i][0], points[i][1]),
                    "end" : point2(points[i + 1][0], points[i + 1][1])
                });
    }
    const closingStart = point2(points[last][0], points[last][1]);
    const closingEnd = point2(points[0][0], points[0][1]);
    if (arcMiddle == undefined)
    {
        skLineSegment(sketch, "closing", { "start" : closingStart, "end" : closingEnd });
    }
    else
    {
        skArc(sketch, "closing", { "start" : closingStart, "mid" : point2(arcMiddle[0], arcMiddle[1]), "end" : closingEnd });
    }
    skSolve(sketch);
    const body = extrudeSketch(context, id + "extrude", sketchId, vector(1, 0, 0), x1 - x0);
    deleteSketch(context, id + "cleanUp", sketchId);
    return body;
}

// Four pins per grid cell, used to cut magnet and screw holes from below
function createPins(context is Context, id is Id, spec is map, radius is ValueWithUnits, depth is ValueWithUnits) returns Query
{
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(-1) });
    for (var i = 0; i < spec.cellsX; i += 1)
    {
        for (var j = 0; j < spec.cellsY; j += 1)
        {
            for (var sideX in [-1, 1])
            {
                for (var sideY in [-1, 1])
                {
                    skCircle(sketch, "pin_" ~ i ~ "_" ~ j ~ "_" ~ (sideX + 1) ~ (sideY + 1), {
                                "center" : point2(i * CELL + sideX * HOLE_INSET, j * CELL + sideY * HOLE_INSET),
                                "radius" : radius
                            });
                }
            }
        }
    }
    skSolve(sketch);
    const pins = extrudeSketch(context, id + "extrude", sketchId, vector(0, 0, 1), depth / millimeter + 1);
    deleteSketch(context, id + "cleanUp", sketchId);
    return pins;
}

// Copies bodies from the first grid cell to all others. Returns only the copies.
function repeatOverCells(context is Context, id is Id, spec is map, bodies is Query) returns Query
{
    var transforms = [];
    var names = [];
    for (var i = 0; i < spec.cellsX; i += 1)
    {
        for (var j = 0; j < spec.cellsY; j += 1)
        {
            if (i + j > 0)
            {
                transforms = append(transforms, transform(vector(i * CELL * millimeter, j * CELL * millimeter, 0 * millimeter)));
                names = append(names, "cell_" ~ i ~ "_" ~ j);
            }
        }
    }
    if (size(transforms) == 0)
    {
        return qNothing();
    }
    opPattern(context, id, { "entities" : bodies, "transforms" : transforms, "instanceNames" : names });
    return qCreatedBy(id, EntityType.BODY);
}

function chamferEdges(context is Context, id is Id, edges is Query, width is number)
{
    opChamfer(context, id, {
                "entities" : edges,
                "chamferType" : ChamferType.EQUAL_OFFSETS,
                "width" : width * millimeter,
                "tangentPropagation" : true
            });
}

function uniteBodies(context is Context, id is Id, bodies is Query)
{
    opBoolean(context, id, { "tools" : bodies, "operationType" : BooleanOperationType.UNION });
}

function subtractBodies(context is Context, id is Id, targets is Query, tools is Query)
{
    opBoolean(context, id, { "tools" : tools, "targets" : targets, "operationType" : BooleanOperationType.SUBTRACTION });
}

function deleteSketch(context is Context, id is Id, sketchId is Id)
{
    opDeleteBodies(context, id, { "entities" : qCreatedBy(sketchId, EntityType.BODY) });
}
