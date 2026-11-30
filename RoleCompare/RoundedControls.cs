using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace D365.RoleCompare {
 // WinForms has no corner radius, so these controls paint their own rounded shapes.

 internal static class Shapes {
  public static GraphicsPath Round(RectangleF r, float radius) {
   var p = new GraphicsPath();
   float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
   if (d <= 1) { p.AddRectangle(r); return p; }
   p.AddArc(r.X, r.Y, d, d, 180, 90);
   p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
   p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
   p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
   p.CloseFigure();
   return p;
  }

  public static Color Behind(Control c) { for (var p = c.Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor; return SystemColors.Control; }

  // Paints a rounded, filled, outlined shape with centred text across the whole control.
  public static void Pill(Graphics g, Control c, float radius, Color fill, Color stroke, Color text) {
   g.Clear(Behind(c));
   g.SmoothingMode = SmoothingMode.AntiAlias;
   using (var path = Round(new RectangleF(0.5f, 0.5f, c.Width - 1.5f, c.Height - 1.5f), radius))
   using (var brush = new SolidBrush(fill))
   using (var pen = new Pen(stroke)) { g.FillPath(brush, path); g.DrawPath(pen, path); }
   TextRenderer.DrawText(g, c.Text, c.Font, c.ClientRectangle, text, fill,
    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
  }
 }

 internal class RoundButton : Button {
  public float Radius = 8;
  public Color Fill = Color.White, HoverFill = Color.WhiteSmoke, Stroke = Color.Silver, TextColor = Color.Black,
   DisabledFill = Color.Gainsboro, DisabledText = Color.Gray;
  bool hover;

  public RoundButton() {
   SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
   FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
  }
  protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
  protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
  protected override void OnPaint(PaintEventArgs e) {
   if (!Enabled) Shapes.Pill(e.Graphics, this, Radius, DisabledFill, DisabledFill, DisabledText);
   else Shapes.Pill(e.Graphics, this, Radius, hover ? HoverFill : Fill, Stroke, TextColor);
  }
 }

 // Filter tab: a fully rounded pill that fills in when selected.
 internal sealed class RoundToggle : RadioButton {
  public Color Fill = Color.White, HoverFill = Color.WhiteSmoke, Stroke = Color.Silver, TextColor = Color.Black,
   OnFill = Color.Navy, OnHoverFill = Color.MidnightBlue, OnText = Color.White;
  bool hover;

  public RoundToggle() {
   SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
   Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
  }
  protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
  protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
  protected override void OnPaint(PaintEventArgs e) {
   float r = Height / 2f;
   if (Checked) Shapes.Pill(e.Graphics, this, r, hover ? OnHoverFill : OnFill, hover ? OnHoverFill : OnFill, OnText);
   else Shapes.Pill(e.Graphics, this, r, hover ? HoverFill : Fill, Stroke, TextColor);
  }
 }

 // Rounded container. With ClipChildren, docked children are clipped to the rounded inner shape
 // so square-cornered controls such as the grid don't poke out of the corners.
 internal sealed class RoundPanel : Panel {
  public float Radius = 10;
  public Color Fill = Color.White, Stroke = Color.Silver;
  public bool ClipChildren;

  public RoundPanel() {
   SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
  }
  public void SetStroke(Color c) { Stroke = c; Invalidate(); }
  protected override void OnPaint(PaintEventArgs e) {
   var g = e.Graphics; g.Clear(Shapes.Behind(this)); g.SmoothingMode = SmoothingMode.AntiAlias;
   using (var path = Shapes.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
   using (var brush = new SolidBrush(Fill))
   using (var pen = new Pen(Stroke)) { g.FillPath(brush, path); g.DrawPath(pen, path); }
  }
  protected override void OnLayout(LayoutEventArgs e) {
   base.OnLayout(e);
   if (!ClipChildren) return;
   foreach (Control c in Controls) {
    if (c.Width <= 0 || c.Height <= 0) continue;
    using (var path = Shapes.Round(new RectangleF(0, 0, c.Width, c.Height), Math.Max(0, Radius - 1))) c.Region = new Region(path);
   }
  }
 }

 // ComboBox can't be made borderless, so this paints over its square border with a rounded one.
 internal sealed class RoundCombo : ComboBox {
  public float Radius = 8;
  public Color Stroke = Color.Silver, FocusStroke = Color.Navy;
  const int WM_PAINT = 0x000F;

  public RoundCombo() { FlatStyle = FlatStyle.Flat; }
  protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
  protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
  protected override void WndProc(ref Message m) {
   base.WndProc(ref m);
   if (m.Msg != WM_PAINT || !IsHandleCreated) return;
   using (var g = Graphics.FromHwnd(Handle)) {
    g.SmoothingMode = SmoothingMode.AntiAlias;
    using (var path = Shapes.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
    using (var outside = new Region(new Rectangle(0, 0, Width, Height)))
    using (var bg = new SolidBrush(Shapes.Behind(this)))
    using (var cover = new Pen(BackColor, 2))
    using (var pen = new Pen(ContainsFocus ? FocusStroke : Stroke)) {
     g.DrawRectangle(cover, 1, 1, Width - 3, Height - 3); // hide the flat square border
     outside.Exclude(path); g.FillRegion(bg, outside);    // clear the corners
     g.DrawPath(pen, path);
    }
   }
  }
 }
}
