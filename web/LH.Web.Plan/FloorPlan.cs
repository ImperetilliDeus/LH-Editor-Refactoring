using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // What the viewer draws. Plan coordinates are world X (plan X) and world Z (plan Y), in Unity units.
    public sealed class FloorPlan
    {
        public int Version { get; set; }
        public List<PlanWall> Walls { get; set; } = new List<PlanWall>();
        public List<PlanRoom> Rooms { get; set; } = new List<PlanRoom>();
        public List<PlanFurniture> Furniture { get; set; } = new List<PlanFurniture>();
        public PlanBounds Bounds { get; set; } = new PlanBounds();
        public List<string> Warnings { get; set; } = new List<string>();
        // Editing only: the vertex handles, the selected wall's index in Walls (-1 for none) and the selected
        // opening's index in that wall's Openings (-1 when the wall itself is selected).
        public List<PlanHandle> Handles { get; set; } = new List<PlanHandle>();
        public int SelectedWall { get; set; } = -1;
        public int SelectedOpening { get; set; } = -1;
        // The selected room's index in Rooms (-1 for none).
        public int SelectedRoom { get; set; } = -1;
        // The selected piece's index in the document's furniture (PlanFurniture.Index), or -1.
        public int SelectedFurniture { get; set; } = -1;
        // The piece being placed, or null.
        public PlanFurniturePreview? FurniturePreview { get; set; }
        // The selected room's wall lists, as indices in Walls: the walls it uses, the walls its baseboard can follow
        // and those of them whose baseboard is on, and whether the room gets baseboards at all.
        public List<int> RoomWallIndices { get; set; } = new List<int>();
        public List<int> RoomBaseboardCandidateIndices { get; set; } = new List<int>();
        public List<int> RoomBaseboardWallIndices { get; set; } = new List<int>();
        public bool RoomBaseboardEligible { get; set; }
    }

    public sealed class PlanHandle
    {
        public int VertexId { get; set; }
        public PlanPoint Point { get; set; } = new PlanPoint();
        // Split points are not draggable in the web version yet.
        public bool IsSplitPoint { get; set; }
    }

    public sealed class PlanWall
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public float Thickness { get; set; }
        public float Height { get; set; }
        // World Y of the wall bottom; an opening's bottom height is measured from here.
        public float BottomY { get; set; }
        // Flat length from start to end, in Unity units (mm / 100).
        public float Length { get; set; }
        public string TextureCode { get; set; } = string.Empty;
        // The wall line split around its openings, in order from start to end.
        public List<PlanSegment> Segments { get; set; } = new List<PlanSegment>();
        // Openings in order along the wall; PlanSegment.OpeningIndex points into this list.
        public List<PlanOpening> Openings { get; set; } = new List<PlanOpening>();
    }

    public sealed class PlanSegment
    {
        public PlanPoint Start { get; set; } = new PlanPoint();
        public PlanPoint End { get; set; } = new PlanPoint();
        public bool IsOpeningSpan { get; set; }
        public int OpeningIndex { get; set; } = -1;
    }

    public sealed class PlanOpening
    {
        public string Type { get; set; } = string.Empty;
        public string TypeKey { get; set; } = string.Empty;
        public float CenterDistance { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public float Depth { get; set; }
        public float BottomY { get; set; }
        public PlanPoint Center { get; set; } = new PlanPoint();
        public string FacingMode { get; set; } = string.Empty;
        // Whether the front shows flipped, Auto decided by the rooms as the editor decides it, and the unit
        // direction the front faces in plan coordinates.
        public bool IsFlipped { get; set; }
        public PlanPoint Front { get; set; } = new PlanPoint();
        // The catalog model (OpeningModelPose): the GLB below the page's public folder (empty without one), the
        // prefab root's Unity world matrix (column by column) and, for parametric models, each part's transform.
        public string Model { get; set; } = string.Empty;
        public List<float> ModelMatrix { get; set; } = new List<float>();
        public List<PlanModelPart> ModelParts { get; set; } = new List<PlanModelPart>();
    }

    public sealed class PlanRoom
    {
        public string Name { get; set; } = string.Empty;
        public string RoomTypeKey { get; set; } = string.Empty;
        public string RoomCode { get; set; } = string.Empty;
        public string NativeCode { get; set; } = string.Empty;
        public string FloorTextureCode { get; set; } = string.Empty;
        public string CeilingTextureCode { get; set; } = string.Empty;
        public bool IsManual { get; set; }
        // Whether the room's walls were picked by hand rather than taken from its wall loop (editing only).
        public bool ManualWallSelection { get; set; }
        // 0 Auto, 1 ForceOn, 2 ForceOff (BaseboardMode).
        public int BaseboardMode { get; set; }
        // Floor area in square metres, as the room panel shows it.
        public float Area { get; set; }
        public List<PlanPoint> Outline { get; set; } = new List<PlanPoint>();
    }

    public sealed class PlanFurniturePreview
    {
        public List<PlanPoint> Footprint { get; set; } = new List<PlanPoint>();
        public bool Valid { get; set; }
    }

    public sealed class PlanFurniture
    {
        // Index in the document's furniture.
        public int Index { get; set; } = -1;
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string LocationCode { get; set; } = string.Empty;
        public int DefectCount { get; set; }
        // The floor outline when the catalog knows the piece (editing only); empty otherwise.
        public List<PlanPoint> Footprint { get; set; } = new List<PlanPoint>();
        // The world heights of the piece's catalog box with the footprint (editing only; both 0 otherwise).
        public float BottomY { get; set; }
        public float TopY { get; set; }
        // The catalog GLB below the page's public folder (editing only; empty without one), and the piece's world
        // transform to place it with: position, Euler angles in degrees (Unity order Z, X, Y) and scale.
        public string Model { get; set; } = string.Empty;
        public PlanVector3 WorldPosition { get; set; } = new PlanVector3();
        public PlanVector3 EulerAngles { get; set; } = new PlanVector3();
        public PlanVector3 Scale { get; set; } = new PlanVector3 { X = 1f, Y = 1f, Z = 1f };
        public string CatalogCode { get; set; } = string.Empty;
        public string ExportCode { get; set; } = string.Empty;
        public PlanPoint Position { get; set; } = new PlanPoint();
        // Degrees about the world Y axis.
        public float RotationY { get; set; }
        public bool IsPlaced { get; set; }
        public string RoomName { get; set; } = string.Empty;
    }

    // A part of a parametric door or window model, local to the prefab root (Unity space): Source is the model node
    // it shows (itself, or the blade or railing bar it copies); Rotation is a quaternion (x, y, z, w).
    public sealed class PlanModelPart
    {
        public string Name { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public bool Active { get; set; }
        public PlanVector3 Position { get; set; } = new PlanVector3();
        public List<float> Rotation { get; set; } = new List<float>();
        public PlanVector3 Scale { get; set; } = new PlanVector3();

        // The profile's paint for this part (ParametricOpeningPartMaterials), or null to keep the model's own.
        public PlanPartMaterial? Material { get; set; }
    }

    // A door or window part's paint: gamma-space colour (r, g, b, a), metallic and smoothness as URP Lit takes them,
    // and whether it blends see-through.
    public sealed class PlanPartMaterial
    {
        public string Name { get; set; } = string.Empty;
        public List<float> Color { get; set; } = new List<float>();
        public float Metallic { get; set; }
        public float Smoothness { get; set; }
        public bool Transparent { get; set; }

        public static PlanPartMaterial? From(ParametricOpeningPartMaterial? material)
        {
            return material == null
                ? null
                : new PlanPartMaterial
                {
                    Name = material.Name,
                    Color = new List<float> { material.R, material.G, material.B, material.A },
                    Metallic = material.Metallic,
                    Smoothness = material.Smoothness,
                    Transparent = material.Transparent,
                };
        }
    }

    // A room finish mesh for the 3D view (EditSession.Finishes) in Unity world space: kind is ceiling, baseboard,
    // threshold or wallFinish; positions are x, y, z per vertex, uvs u, v per vertex (wall finishes in the editor's
    // 0.01 texture units per world unit), triangles wound as Unity draws them; textureCode is the ceiling's ceiling
    // material or the wall finish's wall material, empty for baseboards and thresholds.
    public sealed class PlanFinish
    {
        public string Kind { get; set; } = string.Empty;
        public int RoomIndex { get; set; }
        public string TextureCode { get; set; } = string.Empty;
        public List<float> Positions { get; set; } = new List<float>();
        public List<float> Uvs { get; set; } = new List<float>();
        public List<int> Triangles { get; set; } = new List<int>();
    }

    // A Unity world vector (X, Y up, Z).
    public sealed class PlanVector3
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public static PlanVector3 From(Vector3 vector)
        {
            return new PlanVector3 { X = vector.x, Y = vector.y, Z = vector.z };
        }
    }

    public sealed class PlanPoint
    {
        public float X { get; set; }
        public float Y { get; set; }
    }

    public sealed class PlanBounds
    {
        public bool IsEmpty { get; set; } = true;
        public float MinX { get; set; }
        public float MinY { get; set; }
        public float MaxX { get; set; }
        public float MaxY { get; set; }
    }

    // The result handed to the web page: a plan, or the reason there is none.
    public sealed class PlanLoadResult
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public FloorPlan? Plan { get; set; }
    }
}
