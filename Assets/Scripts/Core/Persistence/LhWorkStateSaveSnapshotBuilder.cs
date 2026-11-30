using LH.Export;

public sealed class LhWorkStateSaveResult
{
    public bool Ok;
    public string Error = string.Empty;
    public LhWorkStateSceneSnapshot Snapshot;
}

// Builds the save snapshot straight from a work state, without a Unity scene: it reads the replayed load
// (LhWorkStateLoadReplay) the way LhWorkStateBuilder reads the scene, so LhWorkStateAssembler gives what saving
// the loaded scene in the editor gives.
public static class LhWorkStateSaveSnapshotBuilder
{
    // useSceneDefaults: rooms without a texture take the catalog's defaults, as the editor app's room manager
    // does. Without it saved codes stay as they are, like the golden files made in edit-mode tests.
    public static LhWorkStateSaveResult Build(LhWorkStateDto source, LhWebCatalogData catalog, bool useSceneDefaults)
    {
        catalog ??= new LhWebCatalogData();
        string error = LhWorkStateLoadReplay.Replay(
            source,
            catalog,
            useSceneDefaults ? catalog.defaultFloorTextureCode : string.Empty,
            useSceneDefaults ? catalog.defaultCeilingTextureCode : string.Empty,
            out LhWorkStateReplay replay);
        if (error.Length > 0)
        {
            return new LhWorkStateSaveResult { Ok = false, Error = error };
        }

        var snapshot = new LhWorkStateSceneSnapshot();
        for (int i = 0; i < replay.Walls.Count; i++)
        {
            snapshot.Walls.Add(ToWallSource(replay.Walls[i]));
        }

        for (int i = 0; i < replay.Rooms.Count; i++)
        {
            snapshot.Rooms.Add(new LhWorkStateRoomSource { Data = replay.Rooms[i].Data, ObjectName = replay.Rooms[i].ObjectName });
        }

        AddFurniture(replay, catalog, snapshot);
        return new LhWorkStateSaveResult { Ok = true, Snapshot = snapshot };
    }

    // The saved .lhscene text, or null with the error when the editor would not load the work state.
    public static string Save(LhWorkStateDto source, LhWebCatalogData catalog, bool useSceneDefaults, out string error)
    {
        LhWorkStateSaveResult result = Build(source, catalog, useSceneDefaults);
        error = result.Error;
        return result.Ok ? LhWorkStateJson.ToJson(LhWorkStateAssembler.Build(result.Snapshot), true) : null;
    }

    private static LhWorkStateWallSource ToWallSource(LhReplayedWall wall)
    {
        if (!wall.IsContainer)
        {
            return new LhWorkStateWallSource
            {
                Name = wall.Name,
                Wall = wall.Wall,
                StartVertexId = wall.Dto.startVertexId,
                EndVertexId = wall.Dto.endVertexId,
                SuppressStartHandle = wall.Dto.suppressStartHandle,
                SuppressEndHandle = wall.Dto.suppressEndHandle,
                StartSplitPoint = wall.Dto.startSplitPoint,
                EndSplitPoint = wall.Dto.endSplitPoint,
            };
        }

        var source = new LhWorkStateWallSource
        {
            Name = wall.Name,
            IsContainer = true,
            Container = wall.Container,
        };

        // Reading Wall.Data gives a segment without an id a fresh one (Wall.EnsureWallId).
        for (int i = 0; i < wall.Segments.Count; i++)
        {
            if (string.IsNullOrEmpty(wall.Segments[i].id))
            {
                wall.Segments[i].id = LhWorkStateLoadReplay.NewWallId();
            }

            source.SegmentWalls.Add(wall.Segments[i]);
        }

        source.Openings.AddRange(wall.Openings);
        return source;
    }

    // Placed furniture only. The save keeps the room the load left while it still holds the piece, else the first
    // room that does, else the load room (FurnitureRoomResolver over every room).
    private static void AddFurniture(LhWorkStateReplay replay, LhWebCatalogData catalog, LhWorkStateSceneSnapshot snapshot)
    {
        for (int i = 0; i < replay.Furniture.Count; i++)
        {
            LhReplayedFurniture piece = replay.Furniture[i];
            if (!piece.Dto.isPlaced)
            {
                continue;
            }

            LhReplayedRoom room = LhWorkStateLoadReplay.ResolveRoom(piece.LoadRoom, replay.Rooms, piece.WorldBounds, piece.Position) ?? piece.LoadRoom;
            var source = new LhWorkStateFurnitureSource
            {
                CatalogCode = piece.Item.code ?? string.Empty,
                ExportCode = FurnitureCatalogRules.ResolveExportCode(piece.Item.exportCode, piece.Item.code ?? string.Empty),
                NativeCode = piece.Item.nativeCode ?? string.Empty,
                Name = piece.Name,
                FurnishLocationCode = piece.Dto.furnishLocationCode ?? string.Empty,
                Position = piece.Position,
                EulerAngles = LhExportRotationMath.Instance.EulerAngles(LhExportRotationMath.Euler(piece.EulerAngles)),
                LocalScale = piece.LocalScale,
                IsPlaced = true,
                RoomName = room != null ? LhWorkStateAssembler.RoomDisplayName(room.Data.RoomName, room.ObjectName) : string.Empty,
                RoomCode = room != null ? LhWorkStateLoadReplay.ResolveRoomCode(room.Data.RoomCode, room.Data.RoomTypeKey, catalog) : string.Empty,
            };
            source.Defects.AddRange(piece.Defects);
            snapshot.Furniture.Add(source);
        }
    }
}
