using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // How close a recognised plan is to the person's answer. Walls are compared by length so that one long wall and
    // the same wall in pieces score alike; openings are paired by position; rooms by overlapping area.
    public sealed class RecognitionScore
    {
        // Wall lengths in world units: all of the answer's, the part some recognised wall lies on, and the same the
        // other way round.
        public float AnswerWallLength { get; set; }
        public float FoundAnswerWallLength { get; set; }
        public float RecognizedWallLength { get; set; }
        public float RightRecognizedWallLength { get; set; }
        // Thickness difference in millimetres summed over the matched answer stretches (one per sample step).
        public float ThicknessErrorSumMm { get; set; }
        public int ThicknessSamples { get; set; }

        public int AnswerOpenings { get; set; }
        public int RecognizedOpenings { get; set; }
        // Paired with an answer opening of the same type (door or window), or of the other type.
        public int MatchedOpenings { get; set; }
        public int WrongTypeOpenings { get; set; }
        public float OpeningWidthErrorSumMm { get; set; }

        public int AnswerRooms { get; set; }
        public int RecognizedRooms { get; set; }
        public int MatchedRooms { get; set; }
        // The best overlap (intersection over union) each answer room has with a recognised room, summed.
        public float RoomOverlapSum { get; set; }

        public float WallRecall => AnswerWallLength > 0f ? FoundAnswerWallLength / AnswerWallLength : 1f;
        public float WallPrecision => RecognizedWallLength > 0f ? RightRecognizedWallLength / RecognizedWallLength : 1f;
        public float MeanThicknessErrorMm => ThicknessSamples > 0 ? ThicknessErrorSumMm / ThicknessSamples : 0f;
        public int MissedOpenings => AnswerOpenings - MatchedOpenings - WrongTypeOpenings;
        public int ExtraOpenings => RecognizedOpenings - MatchedOpenings - WrongTypeOpenings;
        public float MeanOpeningWidthErrorMm => MatchedOpenings + WrongTypeOpenings > 0 ? OpeningWidthErrorSumMm / (MatchedOpenings + WrongTypeOpenings) : 0f;
        public float MeanRoomOverlap => AnswerRooms > 0 ? RoomOverlapSum / AnswerRooms : 1f;

        public void Add(RecognitionScore other)
        {
            AnswerWallLength += other.AnswerWallLength;
            FoundAnswerWallLength += other.FoundAnswerWallLength;
            RecognizedWallLength += other.RecognizedWallLength;
            RightRecognizedWallLength += other.RightRecognizedWallLength;
            ThicknessErrorSumMm += other.ThicknessErrorSumMm;
            ThicknessSamples += other.ThicknessSamples;
            AnswerOpenings += other.AnswerOpenings;
            RecognizedOpenings += other.RecognizedOpenings;
            MatchedOpenings += other.MatchedOpenings;
            WrongTypeOpenings += other.WrongTypeOpenings;
            OpeningWidthErrorSumMm += other.OpeningWidthErrorSumMm;
            AnswerRooms += other.AnswerRooms;
            RecognizedRooms += other.RecognizedRooms;
            MatchedRooms += other.MatchedRooms;
            RoomOverlapSum += other.RoomOverlapSum;
        }
    }

    public static class RecognitionScoring
    {
        // A wall stretch counts as found when a recognised wall's centre line runs within 100 mm of it, at most 10
        // degrees off.
        public const float WallTolerance = 1f;
        // Openings pair when their centres are within 500 mm.
        public const float OpeningTolerance = 5f;
        // A room counts as found when a recognised room overlaps it this much (intersection over union).
        public const float RoomMatchOverlap = 0.8f;

        private const float WallSampleStep = 0.5f;
        private const float RoomSampleStep = 0.5f;
        private const float MillimetersPerUnit = 100f;
        private static readonly float ParallelCosine = Mathf.Cos(10f * Mathf.Deg2Rad);

        public static RecognitionScore Score(LhWorkStateDto recognized, LhWorkStateDto answer)
        {
            var score = new RecognitionScore();
            List<WallLine> answerWalls = Walls(answer);
            List<WallLine> recognizedWalls = Walls(recognized);
            CompareWalls(answerWalls, recognizedWalls, score, true);
            CompareWalls(recognizedWalls, answerWalls, score, false);
            CompareOpenings(Openings(answer), Openings(recognized), score);
            CompareRooms(Rooms(answer), Rooms(recognized), score);
            return score;
        }

        private static void CompareWalls(List<WallLine> from, List<WallLine> against, RecognitionScore score, bool fromAnswer)
        {
            foreach (WallLine wall in from)
            {
                float length = wall.Length;
                if (length <= 0f)
                {
                    continue;
                }

                float found = 0f;
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / WallSampleStep));
                float stepLength = length / steps;
                for (int i = 0; i < steps; i++)
                {
                    Vector2 point = wall.Start + wall.Direction * (stepLength * (i + 0.5f));
                    WallLine? match = Nearest(point, wall.Direction, against);
                    if (match == null)
                    {
                        continue;
                    }

                    found += stepLength;
                    if (fromAnswer)
                    {
                        score.ThicknessErrorSumMm += Mathf.Abs(wall.Thickness - match.Thickness) * MillimetersPerUnit;
                        score.ThicknessSamples++;
                    }
                }

                if (fromAnswer)
                {
                    score.AnswerWallLength += length;
                    score.FoundAnswerWallLength += found;
                }
                else
                {
                    score.RecognizedWallLength += length;
                    score.RightRecognizedWallLength += found;
                }
            }
        }

        private static WallLine? Nearest(Vector2 point, Vector2 direction, List<WallLine> walls)
        {
            WallLine? best = null;
            float bestDistance = WallTolerance;
            foreach (WallLine wall in walls)
            {
                if (Mathf.Abs(Vector2.Dot(direction, wall.Direction)) < ParallelCosine)
                {
                    continue;
                }

                float along = Mathf.Clamp(Vector2.Dot(point - wall.Start, wall.Direction), 0f, wall.Length);
                float distance = (wall.Start + wall.Direction * along - point).magnitude;
                if (distance <= bestDistance)
                {
                    best = wall;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // Closest pairs first, each opening used once.
        private static void CompareOpenings(List<OpeningPoint> answer, List<OpeningPoint> recognized, RecognitionScore score)
        {
            score.AnswerOpenings += answer.Count;
            score.RecognizedOpenings += recognized.Count;
            var pairs = new List<(float Distance, int Answer, int Recognized)>();
            for (int a = 0; a < answer.Count; a++)
            {
                for (int r = 0; r < recognized.Count; r++)
                {
                    float distance = (answer[a].Centre - recognized[r].Centre).magnitude;
                    if (distance <= OpeningTolerance)
                    {
                        pairs.Add((distance, a, r));
                    }
                }
            }

            pairs.Sort((x, y) => x.Distance.CompareTo(y.Distance));
            var usedAnswer = new bool[answer.Count];
            var usedRecognized = new bool[recognized.Count];
            foreach ((float _, int a, int r) in pairs)
            {
                if (usedAnswer[a] || usedRecognized[r])
                {
                    continue;
                }

                usedAnswer[a] = true;
                usedRecognized[r] = true;
                if (string.Equals(answer[a].Type, recognized[r].Type, StringComparison.Ordinal))
                {
                    score.MatchedOpenings++;
                }
                else
                {
                    score.WrongTypeOpenings++;
                }

                score.OpeningWidthErrorSumMm += Mathf.Abs(answer[a].Width - recognized[r].Width) * MillimetersPerUnit;
            }
        }

        private static void CompareRooms(List<List<Vector3>> answer, List<List<Vector3>> recognized, RecognitionScore score)
        {
            score.AnswerRooms += answer.Count;
            score.RecognizedRooms += recognized.Count;
            var pairs = new List<(float Overlap, int Answer, int Recognized)>();
            var best = new float[answer.Count];
            for (int a = 0; a < answer.Count; a++)
            {
                for (int r = 0; r < recognized.Count; r++)
                {
                    float overlap = Overlap(answer[a], recognized[r]);
                    best[a] = Mathf.Max(best[a], overlap);
                    if (overlap >= RoomMatchOverlap)
                    {
                        pairs.Add((overlap, a, r));
                    }
                }

                score.RoomOverlapSum += best[a];
            }

            pairs.Sort((x, y) => y.Overlap.CompareTo(x.Overlap));
            var usedAnswer = new bool[answer.Count];
            var usedRecognized = new bool[recognized.Count];
            foreach ((float _, int a, int r) in pairs)
            {
                if (!usedAnswer[a] && !usedRecognized[r])
                {
                    usedAnswer[a] = true;
                    usedRecognized[r] = true;
                    score.MatchedRooms++;
                }
            }
        }

        // Intersection over union, counted on a 50 mm grid over the two outlines' bounds.
        public static float Overlap(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b)
        {
            Bounds(a, out float aMinX, out float aMinZ, out float aMaxX, out float aMaxZ);
            Bounds(b, out float bMinX, out float bMinZ, out float bMaxX, out float bMaxZ);
            if (aMaxX < bMinX || bMaxX < aMinX || aMaxZ < bMinZ || bMaxZ < aMinZ)
            {
                return 0f;
            }

            float minX = Mathf.Min(aMinX, bMinX);
            float minZ = Mathf.Min(aMinZ, bMinZ);
            float maxX = Mathf.Max(aMaxX, bMaxX);
            float maxZ = Mathf.Max(aMaxZ, bMaxZ);
            int both = 0;
            int either = 0;
            for (float z = minZ + RoomSampleStep * 0.5f; z < maxZ; z += RoomSampleStep)
            {
                for (float x = minX + RoomSampleStep * 0.5f; x < maxX; x += RoomSampleStep)
                {
                    var point = new Vector3(x, 0f, z);
                    bool inA = PolygonXZ.ContainsPoint(point, a);
                    bool inB = PolygonXZ.ContainsPoint(point, b);
                    both += inA && inB ? 1 : 0;
                    either += inA || inB ? 1 : 0;
                }
            }

            return either > 0 ? (float)both / either : 0f;
        }

        private static void Bounds(IReadOnlyList<Vector3> outline, out float minX, out float minZ, out float maxX, out float maxZ)
        {
            minX = minZ = float.MaxValue;
            maxX = maxZ = float.MinValue;
            foreach (Vector3 point in outline)
            {
                minX = Mathf.Min(minX, point.x);
                minZ = Mathf.Min(minZ, point.z);
                maxX = Mathf.Max(maxX, point.x);
                maxZ = Mathf.Max(maxZ, point.z);
            }
        }

        private static List<WallLine> Walls(LhWorkStateDto document)
        {
            var walls = new List<WallLine>();
            foreach (LhWorkWallDto wall in document.walls ?? new List<LhWorkWallDto>())
            {
                if (wall != null)
                {
                    walls.Add(new WallLine(new Vector2(wall.start.x, wall.start.z), new Vector2(wall.end.x, wall.end.z), wall.thickness));
                }
            }

            return walls;
        }

        private static List<OpeningPoint> Openings(LhWorkStateDto document)
        {
            var openings = new List<OpeningPoint>();
            foreach (LhWorkWallDto wall in document.walls ?? new List<LhWorkWallDto>())
            {
                if (wall?.openings == null)
                {
                    continue;
                }

                var line = new WallLine(new Vector2(wall.start.x, wall.start.z), new Vector2(wall.end.x, wall.end.z), wall.thickness);
                foreach (LhWorkOpeningDto opening in wall.openings)
                {
                    if (opening != null)
                    {
                        openings.Add(new OpeningPoint(line.Start + line.Direction * opening.centerDistance, opening.width, opening.type ?? string.Empty));
                    }
                }
            }

            return openings;
        }

        private static List<List<Vector3>> Rooms(LhWorkStateDto document)
        {
            var rooms = new List<List<Vector3>>();
            foreach (LhWorkRoomDto room in document.rooms ?? new List<LhWorkRoomDto>())
            {
                if (room?.boundaryVertices != null && room.boundaryVertices.Count >= 3)
                {
                    rooms.Add(room.boundaryVertices.ConvertAll(vertex => vertex.ToVector3()));
                }
            }

            return rooms;
        }

        private sealed class WallLine
        {
            public WallLine(Vector2 start, Vector2 end, float thickness)
            {
                Start = start;
                Length = (end - start).magnitude;
                Direction = Length > 0f ? (end - start) / Length : Vector2.zero;
                Thickness = thickness;
            }

            public Vector2 Start { get; }
            public Vector2 Direction { get; }
            public float Length { get; }
            public float Thickness { get; }
        }

        private readonly struct OpeningPoint
        {
            public OpeningPoint(Vector2 centre, float width, string type)
            {
                Centre = centre;
                Width = width;
                Type = type;
            }

            public Vector2 Centre { get; }
            public float Width { get; }
            public string Type { get; }
        }
    }

    // Scores samples: the plan as it was exported, and the plan today's recognition makes from the same picture.
    public static class RecognitionBench
    {
        // The document a .lhscene text opens to, or null with the reason.
        public static LhWorkStateDto? Open(string lhsceneText, out string error)
        {
            var session = new EditSession(SceneExporter.Catalog);
            error = session.Open(lhsceneText);
            return error.Length == 0 ? session.Document : null;
        }

        // Recognises the sample's picture again with its calibration and settings and applies it to a new document.
        public static LhWorkStateDto? Rerun(RecognitionSample sample, out string error)
        {
            var session = new EditSession(SceneExporter.Catalog);
            session.New();
            RasterRecognizeOutcome recognized = session.RasterRecognize(sample.Luminance(), sample.Width, sample.Height, sample.Request);
            if (!recognized.Ok)
            {
                error = recognized.Error;
                return null;
            }

            RasterApplyOutcome applied = session.RasterApply(sample.CreateRooms);
            error = applied.Error;
            return applied.Ok ? session.Document : null;
        }
    }
}
