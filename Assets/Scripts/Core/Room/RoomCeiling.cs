// Where a room's ceiling goes when none of its walls can say: the top of a default wall (22 high, standing 0.01
// above the floor plane), measured from the room's floor.
public static class RoomCeiling
{
    public const float DefaultWallTopY = 22.01f;

    public static float FallbackWorldY(float floorY, float defaultWallTopY)
    {
        return floorY + (defaultWallTopY > 0f ? defaultWallTopY : DefaultWallTopY);
    }
}
