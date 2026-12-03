using UnityEngine;

public static partial class RasterWallRecognizer
{
    private const byte NoBand = 0;
    private const byte HorizontalBand = 1;
    private const byte VerticalBand = 2;

    private static bool[] Binarize(byte[] gray, int count, int threshold)
    {
        var dark = new bool[count];
        for (int i = 0; i < count; i++)
        {
            dark[i] = gray[i] <= threshold;
        }

        return dark;
    }

    // Morphological opening with a size x size square: a pixel stays when some fully dark square contains it.
    private static bool[] Open(bool[] mask, int width, int height, int size)
    {
        if (size <= 1)
        {
            return (bool[])mask.Clone();
        }

        var opened = new bool[mask.Length];
        if (size > width || size > height)
        {
            return opened;
        }

        int stride = width + 1;
        var sums = new int[stride * (height + 1)];
        BuildIntegral(mask, width, height, sums);

        int anchorWidth = width - size + 1;
        int anchorHeight = height - size + 1;
        int full = size * size;
        var anchors = new bool[mask.Length];
        for (int y = 0; y < anchorHeight; y++)
        {
            for (int x = 0; x < anchorWidth; x++)
            {
                anchors[y * width + x] = BoxSum(sums, stride, x, y, x + size, y + size) == full;
            }
        }

        BuildIntegral(anchors, width, height, sums);
        for (int y = 0; y < height; y++)
        {
            int y0 = Mathf.Max(0, y - size + 1);
            int y1 = Mathf.Min(y, anchorHeight - 1) + 1;
            for (int x = 0; x < width; x++)
            {
                if (!mask[y * width + x])
                {
                    continue;
                }

                int x0 = Mathf.Max(0, x - size + 1);
                int x1 = Mathf.Min(x, anchorWidth - 1) + 1;
                opened[y * width + x] = x1 > x0 && y1 > y0 && BoxSum(sums, stride, x0, y0, x1, y1) > 0;
            }
        }

        return opened;
    }

    private static void BuildIntegral(bool[] mask, int width, int height, int[] sums)
    {
        int stride = width + 1;
        for (int y = 0; y < height; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < width; x++)
            {
                if (mask[y * width + x])
                {
                    rowSum++;
                }

                sums[(y + 1) * stride + x + 1] = sums[y * stride + x + 1] + rowSum;
            }
        }
    }

    // Sum over [x0, x1) x [y0, y1).
    private static int BoxSum(int[] sums, int stride, int x0, int y0, int x1, int y1)
    {
        return sums[y1 * stride + x1] - sums[y0 * stride + x1] - sums[y1 * stride + x0] + sums[y0 * stride + x0];
    }

    // A pixel belongs to a horizontal wall when its vertical run is no thicker than a wall, and to a vertical wall
    // when its horizontal run is; the longer run wins when both are. Corner and junction squares, where both runs
    // are long, belong to neither and are filled back in when the ends are joined.
    private static byte[] ClassifyBands(bool[] opened, int width, int height, int maxThickness)
    {
        var rowRuns = new int[opened.Length];
        var columnRuns = new int[opened.Length];
        for (int y = 0; y < height; y++)
        {
            int x = 0;
            while (x < width)
            {
                if (!opened[y * width + x])
                {
                    x++;
                    continue;
                }

                int start = x;
                while (x < width && opened[y * width + x])
                {
                    x++;
                }

                for (int i = start; i < x; i++)
                {
                    rowRuns[y * width + i] = x - start;
                }
            }
        }

        for (int x = 0; x < width; x++)
        {
            int y = 0;
            while (y < height)
            {
                if (!opened[y * width + x])
                {
                    y++;
                    continue;
                }

                int start = y;
                while (y < height && opened[y * width + x])
                {
                    y++;
                }

                for (int i = start; i < y; i++)
                {
                    columnRuns[i * width + x] = y - start;
                }
            }
        }

        var bands = new byte[opened.Length];
        for (int i = 0; i < opened.Length; i++)
        {
            if (!opened[i])
            {
                continue;
            }

            bool horizontal = columnRuns[i] <= maxThickness;
            bool vertical = rowRuns[i] <= maxThickness;
            if (horizontal && vertical)
            {
                bands[i] = rowRuns[i] >= columnRuns[i] ? HorizontalBand : VerticalBand;
            }
            else if (horizontal)
            {
                bands[i] = HorizontalBand;
            }
            else if (vertical)
            {
                bands[i] = VerticalBand;
            }
        }

        return bands;
    }
}
