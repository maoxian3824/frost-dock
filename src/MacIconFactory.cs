using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

public static class MacIconFactory
{
    private const int S = 160;

    private static GraphicsPath Squircle(RectangleF rect, float n)
    {
        float cx = rect.Left + rect.Width / 2f;
        float cy = rect.Top + rect.Height / 2f;
        float a = rect.Width / 2f;
        float b = rect.Height / 2f;
        float p = 2f / n;
        List<PointF> pts = new List<PointF>();
        for (int i = 0; i < 160; i++)
        {
            double t = i * Math.PI * 2.0 / 160.0;
            double ct = Math.Cos(t), st = Math.Sin(t);
            float x = cx + a * (float)(Math.Sign(ct) * Math.Pow(Math.Abs(ct), p));
            float y = cy + b * (float)(Math.Sign(st) * Math.Pow(Math.Abs(st), p));
            pts.Add(new PointF(x, y));
        }
        GraphicsPath gp = new GraphicsPath();
        gp.AddPolygon(pts.ToArray());
        gp.CloseFigure();
        return gp;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float rad)
    {
        float d = rad * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static void DrawBase(Graphics g, Color c1, Color c2)
    {
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, S), c1, c2))
            g.FillPath(br, path);
    }

    private static void BorderHighlight(Graphics g)
    {
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        using (Pen p = new Pen(Color.FromArgb(80, Color.White), 2.5f))
            g.DrawPath(p, path);
    }

    private static Bitmap NewCanvas(out Graphics g)
    {
        Bitmap b = new Bitmap(S, S);
        g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        return b;
    }

    public static Bitmap Finder()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        {
            g.SetClip(path);
            using (Brush left = new SolidBrush(Color.FromArgb(92, 194, 255)))
                g.FillRectangle(left, 0, 0, S / 2 + 6, S);
            using (Brush right = new SolidBrush(Color.FromArgb(28, 122, 244)))
                g.FillPolygon(right, new Point[] { new Point(S / 2 + 4, 0), new Point(S, 0), new Point(S, S), new Point(S / 2 - 4, S) });
            using (Pen nose = new Pen(Color.FromArgb(18, 56, 112), 5.5f))
                g.DrawLine(nose, S / 2 + 4, S * 0.28f, S / 2 - 3, S * 0.56f);
            using (Brush eye = new SolidBrush(Color.FromArgb(18, 56, 112)))
            {
                g.FillPath(eye, RoundedRect(new RectangleF(S * 0.27f, S * 0.30f, 8, S * 0.17f), 4));
                g.FillPath(eye, RoundedRect(new RectangleF(S * 0.70f, S * 0.30f, 8, S * 0.17f), 4));
            }
            using (Pen smile = new Pen(Color.FromArgb(18, 56, 112), 6f))
            {
                smile.StartCap = LineCap.Round;
                smile.EndCap = LineCap.Round;
                g.DrawBezier(smile, S * 0.30f, S * 0.64f, S * 0.40f, S * 0.77f, S * 0.60f, S * 0.77f, S * 0.70f, S * 0.64f);
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Safari()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(246, 247, 250), Color.FromArgb(216, 222, 232));

        float cx = S / 2f, cy = S / 2f, r = S * 0.39f;
        using (GraphicsPath circle = new GraphicsPath())
        {
            circle.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            using (LinearGradientBrush blue = new LinearGradientBrush(new PointF(0, cy - r), new PointF(0, cy + r), Color.FromArgb(38, 204, 252), Color.FromArgb(14, 102, 244)))
                g.FillPath(blue, circle);

            for (int i = 0; i < 72; i++)
            {
                double ang = i * 5 * Math.PI / 180.0;
                float len = i % 6 == 0 ? 9 : 5;
                using (Pen p = new Pen(Color.FromArgb(210, Color.White), i % 6 == 0 ? 2.2f : 1.3f))
                {
                    float x1 = cx + (float)Math.Cos(ang) * (r - 4);
                    float y1 = cy + (float)Math.Sin(ang) * (r - 4);
                    float x2 = cx + (float)Math.Cos(ang) * (r - 4 - len);
                    float y2 = cy + (float)Math.Sin(ang) * (r - 4 - len);
                    g.DrawLine(p, x1, y1, x2, y2);
                }
            }

            double a1 = -Math.PI / 4;
            double a2 = 3 * Math.PI / 4;
            float tipR = r * 0.78f, sideW = 10f;
            float nx = (float)Math.Cos(a1 + Math.PI / 2) * sideW;
            float ny = (float)Math.Sin(a1 + Math.PI / 2) * sideW;
            PointF tip1 = new PointF(cx + (float)Math.Cos(a1) * tipR, cy + (float)Math.Sin(a1) * tipR);
            PointF tip2 = new PointF(cx + (float)Math.Cos(a2) * tipR, cy + (float)Math.Sin(a2) * tipR);
            PointF cL = new PointF(cx - nx, cy - ny);
            PointF cR = new PointF(cx + nx, cy + ny);

            using (Brush red = new SolidBrush(Color.FromArgb(255, 59, 48)))
                g.FillPolygon(red, new PointF[] { tip1, cL, cR });
            using (Brush white = new SolidBrush(Color.FromArgb(250, 250, 252)))
                g.FillPolygon(white, new PointF[] { tip2, cL, cR });
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Notes()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        {
            g.SetClip(path);
            using (Brush bg = new SolidBrush(Color.FromArgb(252, 251, 246)))
                g.FillRectangle(bg, 0, 0, S, S);
            using (LinearGradientBrush top = new LinearGradientBrush(new Point(0, 0), new Point(0, 40), Color.FromArgb(253, 214, 94), Color.FromArgb(242, 184, 36)))
                g.FillRectangle(top, 0, 0, S, S * 0.25f);
            using (Pen line = new Pen(Color.FromArgb(215, 214, 210), 4f))
            {
                line.StartCap = LineCap.Round; line.EndCap = LineCap.Round;
                g.DrawLine(line, S * 0.18f, S * 0.41f, S * 0.82f, S * 0.41f);
                g.DrawLine(line, S * 0.18f, S * 0.56f, S * 0.82f, S * 0.56f);
                g.DrawLine(line, S * 0.18f, S * 0.71f, S * 0.62f, S * 0.71f);
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Calculator()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(72, 72, 78), Color.FromArgb(34, 34, 38));
        float startX = S * 0.17f, startY = S * 0.16f, btn = S * 0.185f, gap = S * 0.07f;
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                Color c = Color.FromArgb(214, 214, 220);
                if (row == 0 && col == 0) c = Color.FromArgb(160, 160, 168);
                else if (col == 0) c = Color.FromArgb(150, 150, 158);
                if (row == 2 && col == 2) c = Color.FromArgb(255, 159, 10);
                using (Brush br = new SolidBrush(c))
                    g.FillPath(br, RoundedRect(new RectangleF(startX + col * (btn + gap), startY + row * (btn + gap), btn, btn), 6));
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Terminal()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(62, 63, 68), Color.FromArgb(22, 23, 26));
        using (Font f = new Font("Consolas", S * 0.25f, FontStyle.Bold))
        using (Brush b = new SolidBrush(Color.White))
            g.DrawString(">_", f, b, S * 0.17f, S * 0.25f);
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap AppStore()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(42, 184, 255), Color.FromArgb(20, 118, 240));
        using (Pen p = new Pen(Color.White, S * 0.052f))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            g.DrawLine(p, S * 0.45f, S * 0.30f, S * 0.30f, S * 0.72f);
            g.DrawLine(p, S * 0.55f, S * 0.30f, S * 0.70f, S * 0.72f);
            g.DrawLine(p, S * 0.28f, S * 0.56f, S * 0.72f, S * 0.56f);
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap SettingsGear()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(224, 228, 235), Color.FromArgb(174, 181, 192));

        float cx = S / 2f, cy = S / 2f;
        List<PointF> pts = new List<PointF>();
        int teeth = 8;
        double step = Math.PI * 2 / teeth;
        for (int i = 0; i < teeth; i++)
        {
            double a = i * step;
            double[] angles = { a - step * 0.13, a + step * 0.13, a + step * 0.25, a + step * 0.37 };
            double[] radii = { S * 0.24f, S * 0.24f, S * 0.33f, S * 0.33f };
            // order: root start, tooth start, tooth end, root end
            angles = new double[] { a - step * 0.36, a - step * 0.18, a + step * 0.18, a + step * 0.36 };
            radii = new double[] { S * 0.235f, S * 0.32f, S * 0.32f, S * 0.235f };
            for (int k = 0; k < 4; k++)
                pts.Add(new PointF(cx + (float)Math.Cos(angles[k]) * (float)radii[k], cy + (float)Math.Sin(angles[k]) * (float)radii[k]));
        }

        using (GraphicsPath gear = new GraphicsPath())
        {
            gear.FillMode = FillMode.Winding;
            gear.AddPolygon(pts.ToArray());
            GraphicsPath hole = new GraphicsPath();
            hole.AddEllipse(cx - S * 0.10f, cy - S * 0.10f, S * 0.20f, S * 0.20f);
            hole.Reverse();
            gear.AddPath(hole, false);
            using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 30), new PointF(0, 130), Color.FromArgb(132, 139, 150), Color.FromArgb(88, 94, 105)))
                g.FillPath(br, gear);
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Toolbox()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(255, 174, 46), Color.FromArgb(238, 118, 12));

        // 手柄
        using (Pen hp = new Pen(Color.FromArgb(255, 246, 232), 10f))
        {
            hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
            g.DrawLine(hp, S * 0.36f, S * 0.34f, S * 0.64f, S * 0.34f);
            g.DrawLine(hp, S * 0.36f, S * 0.34f, S * 0.36f, S * 0.44f);
            g.DrawLine(hp, S * 0.64f, S * 0.34f, S * 0.64f, S * 0.44f);
        }
        // 箱体
        using (Brush body = new SolidBrush(Color.FromArgb(255, 246, 232)))
            g.FillPath(body, RoundedRect(new RectangleF(S * 0.2f, S * 0.4f, S * 0.6f, S * 0.38f), 10));
        using (Brush band = new SolidBrush(Color.FromArgb(238, 122, 16)))
            g.FillRectangle(band, S * 0.2f, S * 0.52f, S * 0.6f, S * 0.08f);
        using (Brush latch = new SolidBrush(Color.FromArgb(120, 85, 40)))
            g.FillRectangle(latch, S * 0.46f, S * 0.49f, S * 0.08f, S * 0.14f);

        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap WrapInSquircle(Bitmap icon)
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(252, 252, 253), Color.FromArgb(233, 235, 240));
        BorderHighlight(g);
        int pad = (int)(S * 0.19);
        g.DrawImage(icon, pad, pad, S - 2 * pad, S - 2 * pad);
        g.Dispose();
        return bmp;
    }
}