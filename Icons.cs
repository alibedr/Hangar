using System.Drawing;
using System.Drawing.Drawing2D;

namespace Hangar
{
    public enum IconKind { None, Search, Moon, Sun, More, Front, Close, Plus, Refresh }

    /// <summary>Düğmelerdeki küçük çizgi simgeler (24×24 tasarım alanına göre, verilen kutuya ölçeklenir).</summary>
    public static class Icons
    {
        public static void Draw(Graphics g, IconKind kind, RectangleF box, Color color)
        {
            if (kind == IconKind.None) return;
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = System.Math.Min(box.Width, box.Height) / 24f;
            g.TranslateTransform(box.X + (box.Width - 24 * s) / 2, box.Y + (box.Height - 24 * s) / 2);
            g.ScaleTransform(s, s);
            using (var pen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(color))
            {
                switch (kind)
                {
                    case IconKind.Search:
                        g.DrawEllipse(pen, 4, 4, 14, 14);
                        g.DrawLine(pen, 16, 16, 20.5f, 20.5f);
                        break;
                    case IconKind.Moon:
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(4, 4, 16, 16, 300, 300);
                            path.AddArc(8, 2, 14, 14, 135, -165);
                            path.CloseFigure();
                            g.DrawPath(pen, path);
                        }
                        break;
                    case IconKind.Sun:
                        g.DrawEllipse(pen, 8, 8, 8, 8);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * System.Math.PI / 4;
                            float c = (float)System.Math.Cos(a), sn = (float)System.Math.Sin(a);
                            g.DrawLine(pen, 12 + c * 7, 12 + sn * 7, 12 + c * 9.5f, 12 + sn * 9.5f);
                        }
                        break;
                    case IconKind.More:
                        g.FillEllipse(brush, 4, 10.5f, 3.5f, 3.5f);
                        g.FillEllipse(brush, 10.25f, 10.5f, 3.5f, 3.5f);
                        g.FillEllipse(brush, 16.5f, 10.5f, 3.5f, 3.5f);
                        break;
                    case IconKind.Front:
                        g.DrawLines(pen, new[] { new PointF(14, 4), new PointF(20, 4), new PointF(20, 10) });
                        g.DrawLine(pen, 20, 4, 12, 12);
                        g.DrawLines(pen, new[] { new PointF(18, 14), new PointF(18, 19), new PointF(5, 19), new PointF(5, 6), new PointF(10, 6) });
                        break;
                    case IconKind.Close:
                        g.DrawLine(pen, 6, 6, 18, 18);
                        g.DrawLine(pen, 18, 6, 6, 18);
                        break;
                    case IconKind.Plus:
                        g.DrawLine(pen, 12, 5, 12, 19);
                        g.DrawLine(pen, 5, 12, 19, 12);
                        break;
                    case IconKind.Refresh:
                        g.DrawArc(pen, 5, 5, 14, 14, 300, 290);
                        g.DrawLines(pen, new[] { new PointF(19, 4), new PointF(19, 9), new PointF(14, 9) });
                        break;
                }
            }
            g.Restore(state);
        }
    }
}
