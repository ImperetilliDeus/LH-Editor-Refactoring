using System.Linq;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// The door and window parts the plan hands the 3D view carry the profile paint the editor gives them
// (ParametricOpeningPartMaterials), and other models keep their own materials.
public class OpeningModelPoseTests
{
    private static PlanOpening Build(string typeKey)
    {
        LhWebOpeningType type = SceneExporter.Catalog.openingTypes.Single(candidate => candidate.typeKey == typeKey);
        var opening = new PlanOpening();
        Assert.That(OpeningModelPose.TryBuild(type, Vector3.right, Vector3.zero, 0.9f, 2.1f, 0.2f, false, opening), Is.True);
        Assert.That(opening.ModelParts, Is.Not.Empty);
        return opening;
    }

    [Test]
    public void WhiteDoorParts_AreSeeThroughProfilePaint()
    {
        PlanOpening door = Build("F002");

        Assert.That(door.ModelParts.All(part => part.Material != null && part.Material.Transparent), Is.True);
        PlanModelPart frame = door.ModelParts.First(part => part.Name == "Fixed_Frame_Left");
        Assert.That(frame.Material!.Name, Is.EqualTo("WhiteDoor_Frame"));
        Assert.That(frame.Material.Color, Is.EqualTo(new[] { 0.91f, 0.90f, 0.84f, 0.35f }));
        Assert.That(frame.Material.Smoothness, Is.EqualTo(0.36f));
    }

    [Test]
    public void EntranceDoorAndWhiteWindowParts_ArePainted_VentWindowsKeepTheirMaterials()
    {
        Assert.That(Build("E003").ModelParts.First(part => part.Name == "Fixed_Frame_Left").Material!.Name, Is.EqualTo("EntranceDoor_GreyWhiteFrame"));
        PlanOpening window = Build("S003");
        Assert.That(window.ModelParts.All(part => part.Material != null), Is.True);
        Assert.That(window.ModelParts.Where(part => part.Name.Contains("Glass")).Select(part => part.Material!.Name), Is.EqualTo(new[] { "WhiteWindow_ClearGlass", "WhiteWindow_ClearGlass" }));
        Assert.That(Build("A002").ModelParts.All(part => part.Material == null), Is.True);
        Assert.That(Build("B001").ModelParts.All(part => part.Material == null), Is.True);
    }
}
