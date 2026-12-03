namespace LH.Web.Plan
{
    // The thickness and height walls drawn from now on get, as the "벽 그리기" panel sets them; they start at the
    // editor's new-wall values and stay for the session, like the new-wall texture.
    public sealed partial class EditSession
    {
        // 10 mm: thinner walls or lower ones cannot hold anything.
        public const float MinimumNewWallSize = 0.1f;

        private float newWallThickness = WallThickness;
        private float newWallHeight = WallHeight;

        public float NewWallThickness => newWallThickness;
        public float NewWallHeight => newWallHeight;

        // Sizes in world units; false, changing nothing, when either is below MinimumNewWallSize.
        public bool SetNewWallSize(float thickness, float height)
        {
            if (!(thickness >= MinimumNewWallSize) || !(height >= MinimumNewWallSize))
            {
                return false;
            }

            newWallThickness = thickness;
            newWallHeight = height;
            return true;
        }
    }
}
