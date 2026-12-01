using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        private struct RootTransform
        {
            public Vector3 Position;
            public LhExportRotation Rotation;
            public Vector3 Scale;
        }

        private static LhWallDto BuildWall(LhExportWallSource wall, int wallId, BuildContext context)
        {
            var segments = new List<LhWallSegmentDto>();
            RootTransform root = GetRootTransform(wall, context);
            if (wall.IsContainer)
            {
                BuildContainerSegments(segments, wall, root, context);
            }
            else if (wall.RootWall != null)
            {
                segments.Add(BuildStandaloneSegment());
            }

            LhDtoFactory.FillTransform(
                root.Position,
                context.rotations.EulerAngles(root.Rotation),
                root.Scale,
                out LhVector3Dto position,
                out LhVector3Dto angle,
                out LhVector3Dto scale);
            return new LhWallDto
            {
                name = wall.Name,
                id = wallId,
                position = position,
                angle = angle,
                scale = scale,
                texture = ResolveWallTextureCode(wall, context),
                segments = segments,
            };
        }

        // A wall's transform: centred on the wall line, turned from +X onto the wall direction, and scaled to
        // length, height and thickness.
        private static RootTransform GetRootTransform(LhExportWallSource wall, BuildContext context)
        {
            Vector3 start;
            Vector3 end;
            float centerY;
            float height;
            float thickness;
            Vector3 zeroLengthDirection;
            if (wall.IsContainer)
            {
                start = wall.Container.WallStart;
                end = wall.Container.WallEnd;
                centerY = wall.Container.CenterY;
                height = wall.Container.WallHeight;
                thickness = wall.Container.WallThickness;
                zeroLengthDirection = Vector3.forward;
            }
            else if (wall.RootWall != null)
            {
                start = wall.RootWall.startPoint;
                end = wall.RootWall.endPoint;
                centerY = wall.RootWall.centerY;
                height = wall.RootWall.height;
                thickness = wall.RootWall.thickness;
                zeroLengthDirection = Vector3.right;
            }
            else
            {
                return new RootTransform { Position = Vector3.zero, Rotation = LhExportRotation.Identity, Scale = Vector3.one };
            }

            Vector3 direction = end - start;
            direction.y = 0f;
            float length = direction.magnitude;
            if (length <= 0.000001f)
            {
                direction = zeroLengthDirection;
                length = 0f;
            }
            else
            {
                direction /= length;
            }

            Vector3 position = (start + end) * 0.5f;
            position.y = centerY;
            return new RootTransform
            {
                Position = position,
                Rotation = context.rotations.FromToRotation(Vector3.right, direction),
                Scale = new Vector3(length, height, thickness),
            };
        }

        // The root wall's texture, else the first wall under the root that has one, then the project default.
        private static string ResolveWallTextureCode(LhExportWallSource wall, BuildContext context)
        {
            string selectedCode = wall.RootWall != null ? wall.RootWall.TextureCode : null;
            if (string.IsNullOrWhiteSpace(selectedCode))
            {
                for (int i = 0; i < wall.HierarchyWalls.Count; i++)
                {
                    WallData child = wall.HierarchyWalls[i];
                    if (child != null && !string.IsNullOrWhiteSpace(child.TextureCode))
                    {
                        selectedCode = child.TextureCode;
                        break;
                    }
                }
            }

            return context.textureDefaults != null
                ? RoomTextureCodes.Effective(selectedCode, context.textureDefaults.Wall)
                : selectedCode ?? string.Empty;
        }

        // Splits a wall line into solid stretches and one stretch per opening, in order along the wall.
        // Overlapping openings are not merged; each keeps its own stretch.
        private static void BuildContainerSegments(List<LhWallSegmentDto> results, LhExportWallSource wall, RootTransform root, BuildContext context)
        {
            OpeningContainerData container = wall.Container;
            if (wall.Openings.Count == 0)
            {
                AddContainerSegment(results, wall, null, 0f, container.WallLength, root, context);
                return;
            }

            var orderedOpenings = new List<LhExportOpeningSource>(wall.Openings.Count);
            for (int i = 0; i < wall.Openings.Count; i++)
            {
                if (wall.Openings[i] != null)
                {
                    orderedOpenings.Add(wall.Openings[i]);
                }
            }

            orderedOpenings.Sort((left, right) => left.Data.centerDistance.CompareTo(right.Data.centerDistance));

            float currentDistance = 0f;
            for (int i = 0; i < orderedOpenings.Count; i++)
            {
                LhExportOpeningSource opening = orderedOpenings[i];
                float openingHalfWidth = opening.Data.width * 0.5f;
                float openingStart = Mathf.Clamp(opening.Data.centerDistance - openingHalfWidth, 0f, container.WallLength);
                float openingEnd = Mathf.Clamp(opening.Data.centerDistance + openingHalfWidth, 0f, container.WallLength);

                AddContainerSegment(results, wall, null, currentDistance, openingStart, root, context);
                AddContainerSegment(results, wall, opening, openingStart, openingEnd, root, context);
                currentDistance = Mathf.Max(currentDistance, openingEnd);
            }

            AddContainerSegment(results, wall, null, currentDistance, container.WallLength, root, context);
        }

        private static void AddContainerSegment(
            List<LhWallSegmentDto> results,
            LhExportWallSource wall,
            LhExportOpeningSource attachedOpening,
            float startDistance,
            float endDistance,
            RootTransform root,
            BuildContext context)
        {
            float segmentLength = endDistance - startDistance;
            if (segmentLength <= 0.0001f)
            {
                return;
            }

            OpeningContainerData container = wall.Container;
            float midpointDistance = (startDistance + endDistance) * 0.5f;
            LhVector3Dto position;
            LhVector3Dto angle;
            LhVector3Dto scale;
            if (context.legacyExact)
            {
                BuildLegacySegmentTransform(container, attachedOpening, midpointDistance, segmentLength, out position, out angle, out scale);
            }
            else
            {
                Vector3 segmentCenter = container.WallStart + container.WallDirection * midpointDistance;
                segmentCenter.y = container.CenterY;
                FillRelativeTransform(
                    root,
                    segmentCenter,
                    context.rotations.FromToRotation(Vector3.right, container.WallDirection),
                    new Vector3(segmentLength, container.WallHeight, container.WallThickness),
                    context,
                    out position,
                    out angle,
                    out scale);
            }

            bool isDoor = attachedOpening != null && attachedOpening.Data.type == OpeningPlacementType.Door;
            bool isWindow = attachedOpening != null && attachedOpening.Data.type == OpeningPlacementType.Window;
            results.Add(new LhWallSegmentDto
            {
                position = position,
                angle = angle,
                scale = scale,
                hasInterior = attachedOpening != null,
                door = isDoor ? BuildDoor(attachedOpening, root.Position, root.Rotation, root.Scale, context.legacyExact, context.rotations) : null,
                window = isWindow ? BuildWindow(attachedOpening, root.Position, root.Rotation, root.Scale, context.legacyExact, context.rotations) : null,
            });
        }

        private static LhWallSegmentDto BuildStandaloneSegment()
        {
            LhDtoFactory.FillTransform(Vector3.zero, Vector3.zero, Vector3.one, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);
            return new LhWallSegmentDto
            {
                position = position,
                angle = angle,
                scale = scale,
                hasInterior = false,
                door = null,
                window = null,
            };
        }

        // The legacy format places segments along X only, as fractions of the wall length: the viewer multiplies
        // them by the wall's scale.x, which is that length. Exports before 2026-12 divided by length minus one
        // thickness, so the viewer drew openings wider and solid segments past the wall ends.
        private static void BuildLegacySegmentTransform(
            OpeningContainerData container,
            LhExportOpeningSource attachedOpening,
            float midpointDistance,
            float segmentLength,
            out LhVector3Dto position,
            out LhVector3Dto angle,
            out LhVector3Dto scale)
        {
            float wallLength = Mathf.Max(container.WallLength, 0.000001f);
            float wallThickness = Mathf.Max(container.WallThickness, 0.000001f);
            float halfLengthOffset = midpointDistance - wallLength * 0.5f;
            float depthRatio = attachedOpening != null
                ? SafeDivide(attachedOpening.Data.depth, wallThickness)
                : 1f;

            LhDtoFactory.FillTransform(
                new Vector3(SafeDivide(halfLengthOffset, wallLength), 0f, 0f),
                Vector3.zero,
                new Vector3(SafeDivide(segmentLength, wallLength), 1f, depthRatio),
                out position,
                out angle,
                out scale);
        }

        private static void FillRelativeTransform(
            RootTransform root,
            Vector3 targetPosition,
            LhExportRotation targetRotation,
            Vector3 targetScale,
            BuildContext context,
            out LhVector3Dto position,
            out LhVector3Dto angle,
            out LhVector3Dto scale)
        {
            FillRelativeTransform(root.Position, root.Rotation, root.Scale, targetPosition, targetRotation, targetScale, context.rotations, out position, out angle, out scale);
        }

        private static void FillRelativeTransform(
            Vector3 rootPosition,
            LhExportRotation rootRotation,
            Vector3 rootScale,
            Vector3 targetPosition,
            LhExportRotation targetRotation,
            Vector3 targetScale,
            ILhExportRotationMath rotations,
            out LhVector3Dto position,
            out LhVector3Dto angle,
            out LhVector3Dto scale)
        {
            Vector3 offset = rotations.InverseRotate(rootRotation, targetPosition - rootPosition);
            Vector3 relativePosition = new Vector3(
                SafeDivide(offset.x, rootScale.x),
                SafeDivide(offset.y, rootScale.y),
                SafeDivide(offset.z, rootScale.z));
            Vector3 relativeScale = new Vector3(
                SafeDivide(targetScale.x, rootScale.x),
                SafeDivide(targetScale.y, rootScale.y),
                SafeDivide(targetScale.z, rootScale.z));

            LhDtoFactory.FillTransform(
                relativePosition,
                rotations.EulerAngles(rotations.InverseMultiply(rootRotation, targetRotation)),
                relativeScale,
                out position,
                out angle,
                out scale);
        }

        // The viewer applies this as the opening's local rotation under its segment; a half turn about Y puts the
        // model's front (e.g. the B001 railing) on the other side of the wall.
        private static Vector3 LegacyOpeningAngle(LhExportOpeningSource opening)
        {
            return opening.IsFacingFlipped ? new Vector3(0f, 180f, 0f) : Vector3.zero;
        }

        public static LhDoorDto BuildDoor(
            LhExportOpeningSource opening,
            Vector3 rootPosition,
            LhExportRotation rootRotation,
            Vector3 rootScale,
            bool legacyExact,
            ILhExportRotationMath rotations)
        {
            OpeningTransform(opening, rootPosition, rootRotation, rootScale, legacyExact, rotations, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);
            string defaultCode = legacyExact ? "Pass" : "Door";
            return new LhDoorDto
            {
                isExist = true,
                code = string.IsNullOrWhiteSpace(opening.Data.doorTypeKey) ? defaultCode : opening.Data.doorTypeKey,
                position = position,
                angle = angle,
                scale = scale,
                parametricProfileKey = ParametricProfileKey(opening.Catalog),
                authoredSize = LhVector3Dto.FromVector3(AuthoredSize(opening.Catalog)),
                modelLayoutKind = opening.Catalog.Found ? opening.Catalog.ModelLayoutKind : "Auto",
                collisionPolicy = opening.Catalog.Found ? opening.Catalog.CollisionPolicy : "Auto",
                selectable = !opening.Catalog.Found || opening.Catalog.Selectable,
                width = opening.Data.width,
                height = opening.Data.height,
                depth = opening.Data.depth,
                bottomY = opening.Data.bottomY,
            };
        }

        public static LhWindowDto BuildWindow(
            LhExportOpeningSource opening,
            Vector3 rootPosition,
            LhExportRotation rootRotation,
            Vector3 rootScale,
            bool legacyExact,
            ILhExportRotationMath rotations)
        {
            OpeningTransform(opening, rootPosition, rootRotation, rootScale, legacyExact, rotations, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);
            return new LhWindowDto
            {
                isExist = true,
                code = WindowExportCode(opening.Data.windowTypeKey),
                position = position,
                angle = angle,
                scale = scale,
                parametricProfileKey = ParametricProfileKey(opening.Catalog),
                authoredSize = LhVector3Dto.FromVector3(AuthoredSize(opening.Catalog)),
                modelLayoutKind = opening.Catalog.Found ? opening.Catalog.ModelLayoutKind : "Auto",
                collisionPolicy = opening.Catalog.Found ? opening.Catalog.CollisionPolicy : "Auto",
                selectable = !opening.Catalog.Found || opening.Catalog.Selectable,
                width = opening.Data.width,
                height = opening.Data.height,
                depth = opening.Data.depth,
                bottomY = opening.Data.bottomY,
            };
        }

        // Legacy: identity under the segment, turned half way round when the opening faces the other side.
        // Extended: the model's world transform relative to the wall.
        private static void OpeningTransform(
            LhExportOpeningSource opening,
            Vector3 rootPosition,
            LhExportRotation rootRotation,
            Vector3 rootScale,
            bool legacyExact,
            ILhExportRotationMath rotations,
            out LhVector3Dto position,
            out LhVector3Dto angle,
            out LhVector3Dto scale)
        {
            if (legacyExact)
            {
                LhDtoFactory.FillTransform(Vector3.zero, LegacyOpeningAngle(opening), Vector3.one, out position, out angle, out scale);
                return;
            }

            FillRelativeTransform(
                rootPosition,
                rootRotation,
                rootScale,
                opening.Position,
                opening.Rotation,
                opening.LossyScale,
                rotations ?? LhExportRotationMath.Instance,
                out position,
                out angle,
                out scale);
        }

        private static string ParametricProfileKey(LhExportOpeningCatalogInfo catalog)
        {
            return catalog.Found && catalog.UseParametricModel ? catalog.ParametricProfileKey ?? string.Empty : string.Empty;
        }

        private static Vector3 AuthoredSize(LhExportOpeningCatalogInfo catalog)
        {
            Vector3 size = catalog.AuthoredSize;
            return catalog.Found && catalog.UseParametricModel && size.x > 0f && size.y > 0f && size.z > 0f
                ? size
                : Vector3.zero;
        }

        // The viewer's window preset W001 stands for the generic window, including the Korean name for it.
        public static string WindowExportCode(string windowTypeKey)
        {
            if (string.IsNullOrWhiteSpace(windowTypeKey) ||
                string.Equals(windowTypeKey, "Window", System.StringComparison.Ordinal) ||
                string.Equals(windowTypeKey, "\uCC3D\uBB38", System.StringComparison.Ordinal))
            {
                return "W001";
            }

            return windowTypeKey;
        }
    }
}
