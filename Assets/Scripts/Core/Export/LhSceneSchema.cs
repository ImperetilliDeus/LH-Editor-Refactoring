using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Schema
{
    [Serializable]
    public struct LhSceneDto
    {
        public int version;
        public LhVector3Dto startPoint;
        public List<LhWallDto> wallData;
        public List<LhRoomDto> roomData;
    }

    [Serializable]
    public struct LhLegacySceneDto
    {
        public LhVector3Dto startPoint;
        public List<LhLegacyWallDto> wallData;
        public List<LhLegacyRoomDto> roomData;
    }

    [Serializable]
    public struct LhWallDto
    {
        public string name;
        public int id;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public string texture;
        public List<LhWallSegmentDto> segments;
    }

    [Serializable]
    public struct LhLegacyWallDto
    {
        public string name;
        public int id;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public string texture;
        public List<LhWallSegmentDto> segments;
    }

    [Serializable]
    public struct LhWallSegmentDto
    {
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public bool hasInterior;
        public LhDoorDto door;
        public LhWindowDto window;
    }

    [Serializable]
    public struct LhRoomDto
    {
        public string id;
        public string name;
        public string code;
        public string roomTypeKey;
        public string nativeCode;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public List<int> walls;
        public LhSurfaceDto floor;
        public LhSurfaceDto ceil;
        public LhSurfaceDto baseboard;

        // Optional: entrance threshold stones; an empty mesh means none.
        public LhSurfaceDto threshold;

        // Optional: the room's own wall finish on its side of the walls, textured by code; an empty mesh means none.
        public LhSurfaceDto wallFinish;
        public List<LhFurnitureDto> furnish;
    }

    [Serializable]
    public struct LhLegacyRoomDto
    {
        public string name;
        public string code;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public List<int> walls;
        public LhSurfaceDto floor;
        public LhSurfaceDto ceil;

        // Optional: added after the first viewer release, which ignores it. An empty mesh means no baseboard.
        public LhSurfaceDto baseboard;

        // Optional: added with the entrance threshold stones; viewers before them ignore it. An empty mesh means none.
        public LhSurfaceDto threshold;

        // Optional: added with room wall finishes; viewers before them ignore it. An empty mesh means none.
        public LhSurfaceDto wallFinish;
        public List<LhLegacyFurnitureDto> furnish;
    }

    [Serializable]
    public struct LhSurfaceDto
    {
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public int meshType;
        public LhMeshDto mesh;
        public string texture;
    }

    [Serializable]
    public class LhDoorDto
    {
        public bool isExist;
        public string code;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public string parametricProfileKey;
        public LhVector3Dto authoredSize;
        public string modelLayoutKind;
        public string collisionPolicy;
        public bool selectable;
        public float width;
        public float height;
        public float depth;
        public float bottomY;
    }

    [Serializable]
    public class LhWindowDto
    {
        public bool isExist;
        public string code;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public string parametricProfileKey;
        public LhVector3Dto authoredSize;
        public string modelLayoutKind;
        public string collisionPolicy;
        public bool selectable;
        public float width;
        public float height;
        public float depth;
        public float bottomY;
    }

    [Serializable]
    public struct LhFurnitureDto
    {
        public string name;
        public string code;
        public string nativeCode;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public List<LhFurnitureDefectDto> defects;
    }

    [Serializable]
    public struct LhLegacyFurnitureDto
    {
        public string code;
        public LhVector3Dto position;
        public LhVector3Dto angle;
        public LhVector3Dto scale;
        public List<LhFurnitureDefectDto> defects;
    }

    [Serializable]
    public struct LhFurnitureDefectDto
    {
        public string mntnCd;
        public string locCd;
        public string mtrlCd;
    }

    [Serializable]
    public struct LhMeshDto
    {
        public List<LhVector3Dto> vertices;
        public List<int> triangles;
        public List<LhVector3Dto> normals;
        public List<LhVector2Dto> uvs;
    }

    [Serializable]
    public struct LhVector3Dto
    {
        public float x;
        public float y;
        public float z;

        public static LhVector3Dto FromVector3(Vector3 value)
        {
            return new LhVector3Dto
            {
                x = value.x,
                y = value.y,
                z = value.z,
            };
        }
    }

    [Serializable]
    public struct LhVector2Dto
    {
        public float x;
        public float y;

        public static LhVector2Dto FromVector2(Vector2 value)
        {
            return new LhVector2Dto
            {
                x = value.x,
                y = value.y,
            };
        }
    }

    public static class LhDtoFactory
    {
        public static void FillTransform(Vector3 position, Vector3 angle, Vector3 scale, out LhVector3Dto positionDto, out LhVector3Dto angleDto, out LhVector3Dto scaleDto)
        {
            positionDto = LhVector3Dto.FromVector3(position);
            angleDto = LhVector3Dto.FromVector3(angle);
            scaleDto = LhVector3Dto.FromVector3(scale);
        }
    }
}
