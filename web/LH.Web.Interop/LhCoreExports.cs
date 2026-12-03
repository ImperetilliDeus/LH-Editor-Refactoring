using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using LH.Web.Plan;

namespace LH.Web.Interop
{
    // What the web page can call. Everything crosses the boundary as strings: the page passes file text and
    // gets JSON back, so no .NET object is held by JavaScript.
    [SupportedOSPlatform("browser")]
    public static partial class LhCoreExports
    {
        [JSExport]
        public static string CoreVersion()
        {
            return typeof(LhWorkStateDto).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";
        }

        // Never throws: an unreadable file comes back as { ok: false, error }.
        [JSExport]
        public static string LoadPlan(string lhsceneText)
        {
            return FloorPlanJson.Serialize(FloorPlanBuilder.Load(lhsceneText));
        }

        // mode is "legacy" or "extended". Never throws: { ok, error, json, warnings, errors }.
        [JSExport]
        public static string ExportScene(string lhsceneText, string mode)
        {
            return FloorPlanJson.Serialize(SceneExporter.Export(lhsceneText, mode));
        }

        // Editing (EditApi): every command returns { ok, error, plan, point, text }.
        [JSExport]
        public static string EditNew() => EditApi.New();

        [JSExport]
        public static string EditOpen(string lhsceneText) => EditApi.Open(lhsceneText);

        [JSExport]
        public static string EditPlan() => EditApi.Plan();

        [JSExport]
        public static string EditNewWallSize() => EditApi.NewWallSize();

        [JSExport]
        public static string EditSetNewWallSize(double thicknessMm, double heightMm) => EditApi.SetNewWallSize(thicknessMm, heightMm);

        [JSExport]
        public static string EditSnapDrawPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, int modifiers, double snapRadius) =>
            EditApi.SnapDrawPoint(x, y, hasAnchor, anchorX, anchorY, modifiers, snapRadius);

        [JSExport]
        public static string EditAddWall(double startX, double startY, double endX, double endY) => EditApi.AddWall(startX, startY, endX, endY);

        [JSExport]
        public static string EditSelect(int wallIndex) => EditApi.Select(wallIndex);

        [JSExport]
        public static string EditDeleteSelected() => EditApi.DeleteSelected();

        [JSExport]
        public static string EditBeginDrag(int vertexId) => EditApi.BeginDrag(vertexId);

        [JSExport]
        public static string EditDrag(double x, double y, int modifiers, double snapRadius) => EditApi.Drag(x, y, modifiers, snapRadius);

        [JSExport]
        public static string EditEndDrag() => EditApi.EndDrag();

        [JSExport]
        public static string EditSetLength(double millimetres, bool keepsStartFixed) => EditApi.SetLength(millimetres, keepsStartFixed);

        [JSExport]
        public static string EditSetHeight(double height) => EditApi.SetHeight(height);

        [JSExport]
        public static string EditSetThickness(double thickness) => EditApi.SetThickness(thickness);

        [JSExport]
        public static string EditSetWallTexture(string code) => EditApi.SetWallTexture(code);

        [JSExport]
        public static string EditSurfaceTextures() => EditApi.SurfaceTextures();

        [JSExport]
        public static string EditSave() => EditApi.Save();

        [JSExport]
        public static string EditFinishes() => EditApi.Finishes();

        [JSExport]
        public static string EditSplitWall(int wallIndex, double x, double y) => EditApi.SplitWall(wallIndex, x, y);

        [JSExport]
        public static string EditFurnitureItems() => EditApi.FurnitureItems();

        [JSExport]
        public static string EditFurnitureDefects(string itemCode) => EditApi.FurnitureDefects(itemCode);

        [JSExport]
        public static string EditSetFurnitureDefect(string itemCode, string materialCode, bool selected) => EditApi.SetFurnitureDefect(itemCode, materialCode, selected);

        [JSExport]
        public static string EditSetPendingFurnitureLocation(string itemCode, string location) => EditApi.SetPendingFurnitureLocation(itemCode, location);

        [JSExport]
        public static string EditBeginFurniturePlacement(string itemCode, string location) => EditApi.BeginFurniturePlacement(itemCode, location);

        [JSExport]
        public static string EditPreviewFurniture(double x, double y) => EditApi.PreviewFurniture(x, y);

        [JSExport]
        public static string EditCommitFurniture() => EditApi.CommitFurniture();

        [JSExport]
        public static string EditCancelFurniturePlacement() => EditApi.CancelFurniturePlacement();

        [JSExport]
        public static string EditFurnitureAt(double x, double y) => EditApi.FurnitureAt(x, y);

        [JSExport]
        public static string EditSelectFurniture(int index) => EditApi.SelectFurniture(index);

        [JSExport]
        public static string EditBeginFurnitureMove(int index, double x, double y) => EditApi.BeginFurnitureMove(index, x, y);

        [JSExport]
        public static string EditMoveFurniture(double x, double y) => EditApi.MoveFurniture(x, y);

        [JSExport]
        public static string EditEndFurnitureMove() => EditApi.EndFurnitureMove();

        [JSExport]
        public static string EditRotateFurniture(int direction) => EditApi.RotateFurniture(direction);

        [JSExport]
        public static string EditSetFurnitureLocation(string location) => EditApi.SetFurnitureLocation(location);

        [JSExport]
        public static string EditDeleteSelectedFurniture() => EditApi.DeleteSelectedFurniture();

        [JSExport]
        public static string EditRoomTypes() => EditApi.RoomTypes();

        [JSExport]
        public static string EditRoomAt(double x, double y) => EditApi.RoomAt(x, y);

        [JSExport]
        public static string EditSnapRoomPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, string draftJson, int modifiers, double snapRadius) =>
            EditApi.SnapRoomPoint(x, y, hasAnchor, anchorX, anchorY, draftJson, modifiers, snapRadius);

        [JSExport]
        public static string EditAddRoom(string pointsJson) => EditApi.AddRoom(pointsJson);

        [JSExport]
        public static string EditSelectRoom(int roomIndex) => EditApi.SelectRoom(roomIndex);

        [JSExport]
        public static string EditBeginRoomDrag(int roomIndex, double x, double y, int modifiers) => EditApi.BeginRoomDrag(roomIndex, x, y, modifiers);

        [JSExport]
        public static string EditDragRoom(double x, double y, int modifiers) => EditApi.DragRoom(x, y, modifiers);

        [JSExport]
        public static string EditBeginRoomVertexDrag(int vertexIndex) => EditApi.BeginRoomVertexDrag(vertexIndex);

        [JSExport]
        public static string EditDragRoomVertex(double x, double y, int modifiers, double snapRadius) => EditApi.DragRoomVertex(x, y, modifiers, snapRadius);

        [JSExport]
        public static string EditEndRoomDrag() => EditApi.EndRoomDrag();

        [JSExport]
        public static string EditSetRoomMetadata(string name, string roomCode, string nativeCode, string floorTextureCode, string ceilingTextureCode) =>
            EditApi.SetRoomMetadata(name, roomCode, nativeCode, floorTextureCode, ceilingTextureCode);

        [JSExport]
        public static string EditSetRoomType(string typeKey) => EditApi.SetRoomType(typeKey);

        [JSExport]
        public static string EditSetRoomBaseboardMode(int mode) => EditApi.SetRoomBaseboardMode(mode);

        [JSExport]
        public static string EditStraightenWalls() => EditApi.StraightenWalls();

        // The drawing's bytes arrive as a copy of the page's Uint8Array.
        [JSExport]
        public static string EditCadOpen(byte[] bytes, string extension) => EditApi.CadOpen(bytes, extension);

        [JSExport]
        public static string EditCadImport(double cadUnitToWorldScale, string layersJson) => EditApi.CadImport(cadUnitToWorldScale, layersJson);

        [JSExport]
        public static string EditCadClose() => EditApi.CadClose();

        [JSExport]
        public static string EditSolveOverlay(int pixelWidth, int pixelHeight, double ax, double ay, double bx, double by, double realDistanceMm, double manualRotationDeg)
            => EditApi.SolveOverlay(pixelWidth, pixelHeight, ax, ay, bx, by, realDistanceMm, manualRotationDeg);

        [JSExport]
        public static string EditOverlayDefaults() => EditApi.OverlayDefaults();

        // The picture's luminance arrives as a copy of the page's Uint8Array.
        [JSExport]
        public static string EditRecognizeWalls(byte[] gray, int width, int height, string requestJson) => EditApi.RecognizeWalls(gray, width, height, requestJson);

        [JSExport]
        public static string EditApplyRecognizedWalls(bool createRooms) => EditApi.ApplyRecognizedWalls(createRooms);

        [JSExport]
        public static string EditAutoCreateRooms() => EditApi.AutoCreateRooms();

        [JSExport]
        public static string EditCloseRecognizedWalls() => EditApi.CloseRecognizedWalls();

        [JSExport]
        public static string EditRasterDefaults() => EditApi.RasterDefaults();

        [JSExport]
        public static string EditExportRecognitionSample(string name, string note) => EditApi.ExportRecognitionSample(name, note);

        [JSExport]
        public static string EditRoomWallRows() => EditApi.RoomWallRows();

        [JSExport]
        public static string EditSetRoomWall(int wallIndex, bool inRoom) => EditApi.SetRoomWall(wallIndex, inRoom);

        [JSExport]
        public static string EditFindRoomPerimeterWalls() => EditApi.FindRoomPerimeterWalls();

        [JSExport]
        public static string EditUseAutomaticRoomWalls() => EditApi.UseAutomaticRoomWalls();

        [JSExport]
        public static string EditSetRoomWallBaseboard(int wallIndex, bool hasBaseboard) => EditApi.SetRoomWallBaseboard(wallIndex, hasBaseboard);

        [JSExport]
        public static string EditDeleteSelectedRoom() => EditApi.DeleteSelectedRoom();

        [JSExport]
        public static string EditOpeningTypes() => EditApi.OpeningTypes();

        [JSExport]
        public static string EditSelectOpening(int wallIndex, int openingIndex) => EditApi.SelectOpening(wallIndex, openingIndex);

        [JSExport]
        public static string EditAddOpening(string type, string typeKey) => EditApi.AddOpening(type, typeKey);

        [JSExport]
        public static string EditDeleteSelectedOpening() => EditApi.DeleteSelectedOpening();

        [JSExport]
        public static string EditSetOpeningWidth(double millimetres) => EditApi.SetOpeningWidth(millimetres);

        [JSExport]
        public static string EditSetOpeningHeight(double millimetres) => EditApi.SetOpeningHeight(millimetres);

        [JSExport]
        public static string EditSetOpeningDepth(double millimetres) => EditApi.SetOpeningDepth(millimetres);

        [JSExport]
        public static string EditSetOpeningBottomOffset(double millimetres) => EditApi.SetOpeningBottomOffset(millimetres);

        [JSExport]
        public static string EditSetOpeningModel(string typeKey) => EditApi.SetOpeningModel(typeKey);

        [JSExport]
        public static string EditFlipOpening() => EditApi.FlipOpening();

        [JSExport]
        public static string EditBeginOpeningDrag(int wallIndex, int openingIndex) => EditApi.BeginOpeningDrag(wallIndex, openingIndex);

        [JSExport]
        public static string EditDragOpening(double x, double y) => EditApi.DragOpening(x, y);

        [JSExport]
        public static string EditEndOpeningDrag() => EditApi.EndOpeningDrag();
    }
}
