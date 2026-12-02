namespace LH.Web.Plan
{
    // Straightening walls that lean less than a degree off an axis, as the editor's "Straighten walls" button does
    // (LhWorkStatePersistenceController.StraightenNearAxisWalls). The editor rebuilds its scene from the straightened
    // state; here the document is that state, so the plan simply follows.
    public sealed partial class EditSession
    {
        public LhWallStraightenResult StraightenWalls()
        {
            return LhWorkStateWallStraightener.Straighten(document);
        }
    }
}
