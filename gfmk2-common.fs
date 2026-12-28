FeatureScript 3149;
import(path : "onshape/std/common.fs", version : "3149.0");

// Shared by Gridfinity Bin Mk2 and Gridfinity Base Mk2. This is not a feature by itself: both features
// import this Feature Studio. Everything they use from it has to be exported.
//
// Lengths are plain numbers in millimeters. Units are attached where geometry is created.

// ---------- Gridfinity dimensions (mm) ----------

export const CELL = 42;            // grid pitch
export const UNIT_HEIGHT = 7;      // one height unit (1U)
export const HOLE_INSET = 13;      // magnet and screw holes, from the center of the cell
export const HEIGHT_DECIMALS = 2;  // heights are rounded to 0.01 units (0.07 mm), finer than a printed layer

// ---------- Limits and defaults of settings: [minimum, default, maximum] ----------

export const HALF_CELL_OFFSET_BOUNDS = { (unitless) : [-100, 0, 100] } as IntegerBoundSpec;
export const HEIGHT_OFFSET_BOUNDS = { (unitless) : [-100, 0, 100] } as RealBoundSpec;
// Magnet holes can be up to 9.5 mm wide, clearance included. Anything wider would break through the edge of a bin's foot.
export const MAGNET_DIAMETER_BOUNDS = { (millimeter) : [1, 6, 9] } as LengthBoundSpec;
export const MAGNET_CLEARANCE_BOUNDS = { (millimeter) : [0, 0.1, 0.5] } as LengthBoundSpec;
export const MAGNET_DEPTH_BOUNDS = { (millimeter) : [1, 3, 5] } as LengthBoundSpec;

// ---------- Geometry helpers ----------

// Applies the position settings, which are the same in both features
export function moveToPosition(context is Context, id is Id, body is Query, definition is map)
{
    opTransform(context, id, {
                "bodies" : body,
                "transform" : transform(vector(
                            definition.offsetX * CELL / 2 * millimeter,
                            definition.offsetY * CELL / 2 * millimeter,
                            roundToPrecision(definition.offsetZ, HEIGHT_DECIMALS) * UNIT_HEIGHT * millimeter))
            });
}

export function point2(x is number, y is number) returns Vector
{
    return vector(x * millimeter, y * millimeter);
}

export function horizontalPlane(z is number) returns Plane
{
    return plane(vector(0 * millimeter, 0 * millimeter, z * millimeter), vector(0, 0, 1), vector(1, 0, 0));
}

// Extrudes all regions of a solved sketch, deletes the sketch and returns the new bodies
export function extrudeSketch(context is Context, id is Id, sketchId is Id, direction is Vector, distance is number) returns Query
{
    opExtrude(context, id, {
                "entities" : qSketchRegion(sketchId),
                "direction" : direction,
                "endBound" : BoundingType.BLIND,
                "endDepth" : distance * millimeter
            });
    return qCreatedBy(id, EntityType.BODY);
}

// Draws a rectangle with rounded corners, each with its own radius. A radius of 0 leaves the corner square.
export function sketchOutline(sketch is Sketch, prefix is string, x0 is number, y0 is number, x1 is number, y1 is number, radii is map)
{
    const frontLeft = radii.frontLeft;
    const frontRight = radii.frontRight;
    const backRight = radii.backRight;
    const backLeft = radii.backLeft;
    const near = 1 - sqrt(0.5); // times the radius: from the square corner to the middle of the arc

    skLineSegment(sketch, prefix ~ "front", { "start" : point2(x0 + frontLeft, y0), "end" : point2(x1 - frontRight, y0) });
    if (frontRight > 0)
    {
        skArc(sketch, prefix ~ "frontRightCorner", { "start" : point2(x1 - frontRight, y0), "mid" : point2(x1 - near * frontRight, y0 + near * frontRight), "end" : point2(x1, y0 + frontRight) });
    }
    skLineSegment(sketch, prefix ~ "right", { "start" : point2(x1, y0 + frontRight), "end" : point2(x1, y1 - backRight) });
    if (backRight > 0)
    {
        skArc(sketch, prefix ~ "backRightCorner", { "start" : point2(x1, y1 - backRight), "mid" : point2(x1 - near * backRight, y1 - near * backRight), "end" : point2(x1 - backRight, y1) });
    }
    skLineSegment(sketch, prefix ~ "back", { "start" : point2(x1 - backRight, y1), "end" : point2(x0 + backLeft, y1) });
    if (backLeft > 0)
    {
        skArc(sketch, prefix ~ "backLeftCorner", { "start" : point2(x0 + backLeft, y1), "mid" : point2(x0 + near * backLeft, y1 - near * backLeft), "end" : point2(x0, y1 - backLeft) });
    }
    skLineSegment(sketch, prefix ~ "left", { "start" : point2(x0, y1 - backLeft), "end" : point2(x0, y0 + frontLeft) });
    if (frontLeft > 0)
    {
        skArc(sketch, prefix ~ "frontLeftCorner", { "start" : point2(x0, y0 + frontLeft), "mid" : point2(x0 + near * frontLeft, y0 + near * frontLeft), "end" : point2(x0 + frontLeft, y0) });
    }
}

// A vertical block with rounded corners. The outline is the box shrunk by the inset on every side.
// The bottom and top edges can have 45 degree chamfers.
export function createBlock(context is Context, id is Id, bounds is map, inset is number, radius is number, z0 is number, z1 is number,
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

export function createBox(context is Context, id is Id, x0 is number, y0 is number, x1 is number, y1 is number, z0 is number, z1 is number) returns Query
{
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(z0) });
    skRectangle(sketch, "outline", { "firstCorner" : point2(x0, y0), "secondCorner" : point2(x1, y1) });
    skSolve(sketch);
    const body = extrudeSketch(context, id + "extrude", sketchId, vector(0, 0, 1), z1 - z0);
    deleteSketch(context, id + "cleanUp", sketchId);
    return body;
}

// Four pins per grid cell, used to cut magnet and screw holes
export function createPins(context is Context, id is Id, spec is map, radius is number, z0 is number, z1 is number) returns Query
{
    const sketchId = id + "sketch";
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : horizontalPlane(z0) });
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
                                "radius" : radius * millimeter
                            });
                }
            }
        }
    }
    skSolve(sketch);
    const pins = extrudeSketch(context, id + "extrude", sketchId, vector(0, 0, 1), z1 - z0);
    deleteSketch(context, id + "cleanUp", sketchId);
    return pins;
}

// Copies bodies from the first grid cell to all others. Returns only the copies.
export function repeatOverCells(context is Context, id is Id, spec is map, bodies is Query) returns Query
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

export function chamferEdges(context is Context, id is Id, edges is Query, width is number)
{
    opChamfer(context, id, {
                "entities" : edges,
                "chamferType" : ChamferType.EQUAL_OFFSETS,
                "width" : width * millimeter,
                "tangentPropagation" : true
            });
}

export function uniteBodies(context is Context, id is Id, bodies is Query)
{
    opBoolean(context, id, { "tools" : bodies, "operationType" : BooleanOperationType.UNION });
}

export function subtractBodies(context is Context, id is Id, targets is Query, tools is Query)
{
    opBoolean(context, id, { "tools" : tools, "targets" : targets, "operationType" : BooleanOperationType.SUBTRACTION });
}

export function deleteSketch(context is Context, id is Id, sketchId is Id)
{
    opDeleteBodies(context, id, { "entities" : qCreatedBy(sketchId, EntityType.BODY) });
}
