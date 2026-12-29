using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Native vector geometry for the VibeConfig brand. Render every icon size directly.
internal static class BuildIcon
{
    private static Bitmap Render(int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / 64f, size / 64f);
            using (var path = new GraphicsPath())
            {
                path.AddArc(2, 2, 22, 22, 180, 90);
                path.AddArc(40, 2, 22, 22, 270, 90);
                path.AddArc(40, 40, 22, 22, 0, 90);
                path.AddArc(2, 40, 22, 22, 90, 90);
                path.CloseFigure();
                using (var fill = new SolidBrush(Color.FromArgb(12, 12, 15))) g.FillPath(fill, path);
                using (var border = new Pen(Color.FromArgb(70, 71, 77), 1.8f)) g.DrawPath(border, path);
            }
            using (var pen = new Pen(Color.FromArgb(156, 157, 164), 3f))
            {
                pen.LineJoin = LineJoin.Miter;
                g.DrawLines(pen, new[] { new Point(10, 21), new Point(10, 10), new Point(21, 10) });
                g.DrawLines(pen, new[] { new Point(43, 10), new Point(54, 10), new Point(54, 21) });
                g.DrawLines(pen, new[] { new Point(10, 43), new Point(10, 54), new Point(21, 54) });
                g.DrawLines(pen, new[] { new Point(43, 54), new Point(54, 54), new Point(54, 43) });
            }
            // The red monogram reads as both a V and a descending signal.
            using (var red = new SolidBrush(Color.FromArgb(247, 45, 52)))
                g.FillPolygon(red, new[] { new Point(14, 18), new Point(24, 18), new Point(32, 39), new Point(40, 18), new Point(50, 18), new Point(36, 49), new Point(28, 49) });
        }
        return bitmap;
    }

    private static byte[] Dib(Bitmap image)
    {
        int w = image.Width, h = image.Height;
        int maskStride = ((w + 31) / 32) * 4;
        using (var memory = new MemoryStream())
        using (var writer = new BinaryWriter(memory))
        {
            writer.Write(40); writer.Write(w); writer.Write(h * 2);
            writer.Write((short)1); writer.Write((short)32);
            writer.Write(0); writer.Write(w * h * 4 + maskStride * h);
            writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
            for (int y = h - 1; y >= 0; y--)
                for (int x = 0; x < w; x++)
                {
                    Color c = image.GetPixel(x, y);
                    writer.Write(c.B); writer.Write(c.G); writer.Write(c.R); writer.Write(c.A);
                }
            for (int y = h - 1; y >= 0; y--)
            {
                byte[] mask = new byte[maskStride];
                for (int x = 0; x < w; x++)
                    if (image.GetPixel(x, y).A == 0) mask[x / 8] |= (byte)(0x80 >> (x % 8));
                writer.Write(mask);
            }
            writer.Flush();
            return memory.ToArray();
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 1;
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        byte[][] data = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++) using (Bitmap image = Render(sizes[i])) data[i] = Dib(image);
        using (var writer = new BinaryWriter(File.Create(args[0])))
        {
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                writer.Write((byte)0); writer.Write((byte)0);
                writer.Write((short)1); writer.Write((short)32);
                writer.Write(data[i].Length); writer.Write(offset);
                offset += data[i].Length;
            }
            foreach (byte[] frame in data) writer.Write(frame);
        }
        using (Bitmap preview = Render(256)) preview.Save(args[1], ImageFormat.Png);
        Console.WriteLine("VibeConfig icon created (9 sizes, 16-256 px).");
        return 0;
    }
}
