using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins where a room's wall finish goes and which rooms get one; the same file also runs in core/LH.Core.Tests.
public class WallFinishLayoutXZTests
{
    private const float Tolerance = 0.0001f;
    private const float Thickness = 1.5f;
    private const float Bottom = 0.01f;
    private const float Top = 22.01f;

    // A 10 x 10 room drawn on the centerlines of four walls, counter-clockwise.
    private static readonly List<Vector3> Room = new List<Vector3>
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(10f, 0f, 0f),
        new Vector3(10f, 0f, 10f),
        new Vector3(0f, 0f, 10f),
    };

    [Test]
    public void PlainRoom_GetsOneFullHeightFaceOnEachWallJustInFrontOfIt()
    {
        List<WallFinishQuad> quads = Build(Walls(null));

        Assert.That(quads, Has.Count.EqualTo(4));
        float faceOffset = Thickness * 0.5f + WallFinishLayoutXZ.FaceOffset;
        for (int i = 0; i < quads.Count; i++)
        {
            WallFinishQuad quad = quads[i];
            Assert.That(quad.BottomY, Is.EqualTo(Bottom).Within(Tolerance));
            Assert.That(quad.TopY, Is.EqualTo(Top).Within(Tolerance));

            // Every face stands inside the room, just off the wall face, and faces into the room.
            Vector3 middle = (quad.Start + quad.End) * 0.5f;
            Vector3 toCenter = new Vector3(5f, 0f, 5f) - middle;
            Assert.That(Vector3.Dot(quad.Normal, toCenter), Is.GreaterThan(0f));
            float distanceFromCenterline = Mathf.Min(Mathf.Min(middle.x, 10f - middle.x), Mathf.Min(middle.z, 10f - middle.z));
            Assert.That(distanceFromCenterline, Is.EqualTo(faceOffset).Within(Tolerance));
        }
    }

    [Test]
    public void Door_LeavesAHoleWithTheWallAboveItCovered()
    {
        List<WallFinishQuad> quads = Build(Walls(new WallOpeningSpan(3f, 7f, Bottom, Bottom + 21f, true)));

        List<WallFinishQuad> bottomWall = quads.FindAll(quad => quad.Start.z < 1f && quad.End.z < 1f);
        Assert.That(bottomWall, Has.Count.EqualTo(3), "left of the door, above it, right of it");
        WallFinishQuad above = bottomWall.Find(quad => quad.BottomY > Bottom + Tolerance);
        Assert.That(above.BottomY, Is.EqualTo(Bottom + 21f).Within(Tolerance));
        Assert.That(above.TopY, Is.EqualTo(Top).Within(Tolerance));
        Assert.That(Mathf.Min(above.Start.x, above.End.x), Is.EqualTo(3f).Within(Tolerance));
        Assert.That(Mathf.Max(above.Start.x, above.End.x), Is.EqualTo(7f).Within(Tolerance));
    }

    [Test]
    public void Window_LeavesTheWallBelowAndAboveItCovered()
    {
        List<WallFinishQuad> quads = Build(Walls(new WallOpeningSpan(3f, 7f, 8f, 18f, false)));

        List<WallFinishQuad> underWindow = quads.FindAll(quad =>
            quad.Start.z < 1f && Mathf.Abs(Mathf.Min(quad.Start.x, quad.End.x) - 3f) < Tolerance);
        Assert.That(underWindow, Has.Count.EqualTo(2));
        Assert.That(underWindow.Exists(quad => Mathf.Abs(quad.TopY - 8f) < Tolerance && Mathf.Abs(quad.BottomY - Bottom) < Tolerance));
        Assert.That(underWindow.Exists(quad => Mathf.Abs(quad.BottomY - 18f) < Tolerance && Mathf.Abs(quad.TopY - Top) < Tolerance));
    }

    [Test]
    public void Mesh_TilesAsTheEditorTilesWalls()
    {
        List<WallFinishQuad> quads = Build(Walls(null));
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        WallFinishLayoutXZ.AppendMesh(quads, Vector3.zero, vertices, normals, uvs, triangles);

        Assert.That(vertices, Has.Count.EqualTo(quads.Count * 4));
        Assert.That(triangles, Has.Count.EqualTo(quads.Count * 6));
        float width = Vector3.Distance(vertices[0], vertices[1]);
        Assert.That(uvs[1].x - uvs[0].x, Is.EqualTo(width * WallFinishLayoutXZ.TextureRepeatsPerUnit).Within(Tolerance));
        Assert.That(uvs[3].y - uvs[0].y, Is.EqualTo((Top - Bottom) * WallFinishLayoutXZ.TextureRepeatsPerUnit).Within(Tolerance));
    }

    [Test]
    public void Rules_PickTheFirstMatchingRoomTypeAndLeaveOthersBare()
    {
        List<WallFinishRule> rules = WallFinishRules.Defaults();

        Assert.That(WallFinishRules.FinishTextureCode("욕실1", "욕실1", rules), Is.EqualTo("W007"));
        Assert.That(WallFinishRules.FinishTextureCode("공용화장실", string.Empty, rules), Is.EqualTo("W007"));
        Assert.That(WallFinishRules.FinishTextureCode("실외기실", "실외기실", rules), Is.EqualTo("W003"));
        Assert.That(WallFinishRules.FinishTextureCode("발코니1", "발코니1", rules), Is.EqualTo("W003"));
        Assert.That(WallFinishRules.FinishTextureCode(string.Empty, "세탁실", rules), Is.EqualTo("W003"), "a room with no type is judged by its name");
        Assert.That(WallFinishRules.FinishTextureCode("침실1", "침실1", rules), Is.Empty);

        rules.Insert(0, new WallFinishRule("W007", "욕실"));
        Assert.That(WallFinishRules.FinishTextureCode("욕실1", "욕실1", rules), Is.EqualTo("W007"));
    }

    private static List<WallFinishQuad> Build(List<BaseboardWallInput> walls)
    {
        var quads = new List<WallFinishQuad>();
        WallFinishLayoutXZ.BuildQuads(Room, walls, quads);
        return quads;
    }

    // The bottom wall (z = 0) carries the opening, if any.
    private static List<BaseboardWallInput> Walls(WallOpeningSpan? bottomOpening)
    {
        WallOpeningSpan[] openings = bottomOpening.HasValue ? new[] { bottomOpening.Value } : null;
        return new List<BaseboardWallInput>
        {
            new BaseboardWallInput("bottom", new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), Thickness, Bottom, null, openings, Top),
            new BaseboardWallInput("right", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 10f), Thickness, Bottom, null, null, Top),
            new BaseboardWallInput("top", new Vector3(10f, 0f, 10f), new Vector3(0f, 0f, 10f), Thickness, Bottom, null, null, Top),
            new BaseboardWallInput("left", new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, 0f), Thickness, Bottom, null, null, Top),
        };
    }
}
