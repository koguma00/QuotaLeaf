using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
class Logo
{
    static void Main()
    {
        using (var image = new Bitmap(128, 128)) using (var g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var dark = new SolidBrush(Color.FromArgb(14, 43, 48))) g.FillEllipse(dark, 1, 1, 126, 126);
            using (var path = new GraphicsPath()) using (var fill =
                                                             new SolidBrush(Color.FromArgb(97, 233, 187)))
            {
                path.AddBezier(32, 88, 17, 41, 71, 36, 99, 25);
                path.AddBezier(99, 25, 102, 83, 77, 105, 32, 88);
                g.FillPath(fill, path);
            }
            using (var pen = new Pen(Color.FromArgb(14, 43, 48), 7))
            {
                pen.EndCap = LineCap.Round;
                g.DrawBezier(pen, 27, 100, 40, 79, 64, 66, 77, 53);
            }
            image.Save("assets/icon.png", System.Drawing.Imaging.ImageFormat.Png);
            var png = File.ReadAllBytes("assets/icon.png");
            using (var w = new BinaryWriter(File.Create("assets/leaf.ico")))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(new byte[] { 128, 128, 0, 0, 1, 0, 32, 0 });
                w.Write(png.Length);
                w.Write(22);
                w.Write(png);
            }
        }
    }
}
