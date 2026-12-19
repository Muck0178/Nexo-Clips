using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace NexoClips;

sealed class RegionSelector : Form
{
    readonly Bitmap frozen;
    Point anchor;
    bool drawing;
    Rectangle box;
    internal RegionSelector(Bitmap test)
    {
        frozen = test;
        ClientSize = test.Size;
    }
    internal Bitmap TestCrop()
    {
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 320, 180, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 20, 20, 0));
        return Crop();
    }
    public RegionSelector()
    {
        var area = SystemInformation.VirtualScreen;
        frozen = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(frozen))
            g.CopyFromScreen(area.Location, Point.Empty, area.Size);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = area;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        Shown += (_, _) => { Bounds = area; Activate(); };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(frozen, 0, 0);
        using var shade = new SolidBrush(Color.FromArgb(108, 0, 0, 0));
        g.FillRectangle(shade, ClientRectangle);
        if (drawing && box.Width > 0 && box.Height > 0)
        {
            g.DrawImage(frozen, box, box, GraphicsUnit.Pixel);
            using var pen = new Pen(Color.FromArgb(238, 178, 72), 1);
            g.DrawRectangle(pen, box);
        }
        string label = drawing ? $" {box.Width} × {box.Height} px " : Local(" Arrastra para recortar    /    Esc para cancelar ", " Drag to select    /    Esc to cancel ");
        var size = TextRenderer.MeasureText(label, Font);
        var pt = PointToClient(Control.MousePosition);
        var at = new Point(Math.Clamp(pt.X + 18, 0, Math.Max(0, Width - size.Width)), Math.Clamp(pt.Y + 20, 0, Math.Max(0, Height - size.Height)));
        TextRenderer.DrawText(g, label, Font, at, Color.White, Color.FromArgb(26, 27, 29));
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            DialogResult = DialogResult.Cancel;
            return;
        }
        anchor = e.Location;
        drawing = true;
        Capture = true;
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (drawing)
            box = Rectangle.Intersect(ClientRectangle, Rectangle.FromLTRB(Math.Min(anchor.X, e.X), Math.Min(anchor.Y, e.Y), Math.Max(anchor.X, e.X), Math.Max(anchor.Y, e.Y)));
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!drawing)
            return;
        OnMouseMove(e);
        Capture = false;
        drawing = false;
        if (box.Width >= 2 && box.Height >= 2)
            DialogResult = DialogResult.OK;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
            DialogResult = DialogResult.Cancel;
    }
    public Bitmap Crop() => frozen.Clone(box, PixelFormat.Format24bppRgb);
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            frozen?.Dispose();
        base.Dispose(disposing);
    }
}

