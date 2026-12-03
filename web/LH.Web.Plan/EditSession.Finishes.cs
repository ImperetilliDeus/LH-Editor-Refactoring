using System.Collections.Generic;
using LH.Export;
using LH.Schema;
using UnityEngine;

namespace LH.Web.Plan
{
    // The room finishes the 3D view adds to walls and floors, taken from the export the document makes now (the same
    // meshes the mobile viewer gets): ceilings, baseboards, entrance threshold stones and door sills, and the wall
    // finishes of rooms such as bathrooms. The export builds them as the editor view does.
    public sealed partial class EditSession
    {
        public const string CeilingFinish = "ceiling";
        public const string BaseboardFinish = "baseboard";
        public const string ThresholdFinish = "threshold";
        public const string WallFinish = "wallFinish";

        public List<PlanFinish>? Finishes(out string error)
        {
            string? text = Save(out error);
            if (text == null)
            {
                return null;
            }

            LhWorkStateDto? state = LhWorkStateJson.FromJson(text);
            if (state == null)
            {
                error = "작업 상태를 읽지 못했습니다.";
                return null;
            }

            LhWorkStateExportResult snapshot = LhWorkStateExportSnapshotBuilder.Build(state, catalog, true);
            if (!snapshot.Ok)
            {
                error = snapshot.Error;
                return null;
            }

            LhSceneDto scene = LhSceneExportAssembler.Build(snapshot.Snapshot, LhExportRotationMath.Instance);
            var finishes = new List<PlanFinish>();
            if (scene.roomData == null)
            {
                return finishes;
            }

            for (int i = 0; i < scene.roomData.Count; i++)
            {
                LhRoomDto room = scene.roomData[i];
                Vector3 roomPosition = ToVector3(room.position);
                AddFinish(finishes, i, CeilingFinish, room.ceil, roomPosition);
                AddFinish(finishes, i, BaseboardFinish, room.baseboard, roomPosition);
                AddFinish(finishes, i, ThresholdFinish, room.threshold, roomPosition);
                AddFinish(finishes, i, WallFinish, room.wallFinish, roomPosition);
            }

            return finishes;
        }

        // A mesh surface (meshType 1) in world space. Room surfaces are never turned; their mesh vertices are local to
        // the room position plus the surface's offset and scale.
        private static void AddFinish(List<PlanFinish> finishes, int roomIndex, string kind, LhSurfaceDto surface, Vector3 roomPosition)
        {
            if (surface.meshType != 1 || surface.mesh.vertices == null || surface.mesh.triangles == null || surface.mesh.triangles.Count == 0)
            {
                return;
            }

            Vector3 offset = roomPosition + ToVector3(surface.position);
            Vector3 scale = ToVector3(surface.scale);
            var finish = new PlanFinish { Kind = kind, RoomIndex = roomIndex, TextureCode = surface.texture ?? string.Empty };
            for (int v = 0; v < surface.mesh.vertices.Count; v++)
            {
                Vector3 world = offset + Vector3.Scale(scale, ToVector3(surface.mesh.vertices[v]));
                finish.Positions.Add(world.x);
                finish.Positions.Add(world.y);
                finish.Positions.Add(world.z);
                LhVector2Dto uv = surface.mesh.uvs != null && v < surface.mesh.uvs.Count ? surface.mesh.uvs[v] : default;
                finish.Uvs.Add(uv.x);
                finish.Uvs.Add(uv.y);
            }

            finish.Triangles.AddRange(surface.mesh.triangles);
            finishes.Add(finish);
        }

        private static Vector3 ToVector3(LhVector3Dto value)
        {
            return new Vector3(value.x, value.y, value.z);
        }
    }
}
