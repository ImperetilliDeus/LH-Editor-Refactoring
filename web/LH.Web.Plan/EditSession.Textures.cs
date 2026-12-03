using System;
using System.Collections.Generic;

namespace LH.Web.Plan
{
    // Wall textures, as the editor's material panel paints them (SelectMaterialPanelController.ApplySelectedWallMaterial):
    // the selected wall takes the material's code, a wall with doors and windows as a whole, and walls drawn
    // afterwards start with it too. Floor and ceiling codes go through SetRoomMetadata.
    public sealed partial class EditSession
    {
        // The code walls drawn from now on get, like DrawManager's default wall material; empty until one is chosen.
        private string newWallTextureCode = string.Empty;

        public IReadOnlyList<LhWebSurfaceTexture> SurfaceTextures => catalog.surfaceTextures ?? new List<LhWebSurfaceTexture>();

        // The code a wall, floor or ceiling without one shows (RoomManager's defaults in SampleScene).
        public string DefaultTextureCode(string category)
        {
            switch (category)
            {
                case LhWebSurfaceTexture.Wall:
                    return catalog.defaultWallTextureCode ?? string.Empty;
                case LhWebSurfaceTexture.Floor:
                    return catalog.defaultFloorTextureCode ?? string.Empty;
                case LhWebSurfaceTexture.Ceiling:
                    return catalog.defaultCeilingTextureCode ?? string.Empty;
                default:
                    return string.Empty;
            }
        }

        public bool SetWallTexture(string code)
        {
            if (SelectedWall < 0 || !IsOfferedTexture(LhWebSurfaceTexture.Wall, code))
            {
                return false;
            }

            document.walls[SelectedWall].textureCode = code;
            newWallTextureCode = code;
            return true;
        }

        private bool IsOfferedTexture(string category, string code)
        {
            foreach (LhWebSurfaceTexture texture in SurfaceTextures)
            {
                if (texture != null &&
                    string.Equals(texture.category, category, StringComparison.Ordinal) &&
                    string.Equals(texture.code, code, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
