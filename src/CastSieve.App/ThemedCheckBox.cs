using System.Drawing.Drawing2D;

namespace CastSieve.App;

/// <summary>
/// チェックボックス。ダークのときだけ自分で描き、オンを「青地に白いチェック」、オフを「枠だけ」にして見分けやすくする。
/// ライトのときは標準の描き方のまま。
/// </summary>
internal sealed class ThemedCheckBox : CheckBox
{
    private Palette? _dark;
    private bool _hover;

    private int BoxSize => LogicalToDeviceUnits(15);
    private int TextGap => LogicalToDeviceUnits(5);

    /// <summary>ダークの配色を渡すと自分で描く。null なら標準の描き方に戻す。</summary>
    public void SetDarkPalette(Palette? palette)
    {
        _dark = palette;
        FlatStyle = palette != null ? FlatStyle.Flat : FlatStyle.Standard; // 変わると AutoSize の大きさも計算し直される
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (_dark == null) return base.GetPreferredSize(proposedSize);

        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(
            BoxSize + TextGap + text.Width + Padding.Horizontal,
            Math.Max(BoxSize, text.Height) + LogicalToDeviceUnits(4) + Padding.Vertical);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_dark is not { } p)
        {
            base.OnPaint(e);
            return;
        }

        var g = e.Graphics;
        g.Clear(BackColor);

        int size = BoxSize;
        var box = new Rectangle(Padding.Left, (Height - size) / 2, size - 1, size - 1);
        var colors = Checked ? p.CheckOn : p.CheckOff;
        if (!Enabled) colors = Checked ? p.CheckOnDisabled : p.CheckOffDisabled;
        var border = Enabled && _hover ? p.Text : colors.Border;

        using (var fill = new SolidBrush(colors.Back))
            g.FillRectangle(fill, box);
        using (var pen = new Pen(border, LogicalToDeviceUnits(1)))
            g.DrawRectangle(pen, box);

        if (Checked)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(colors.Fore, size / 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(box.Left + box.Width * 0.22f, box.Top + box.Height * 0.52f),
                new PointF(box.Left + box.Width * 0.42f, box.Top + box.Height * 0.72f),
                new PointF(box.Left + box.Width * 0.79f, box.Top + box.Height * 0.30f),
            });
            g.SmoothingMode = old;
        }

        int textLeft = Padding.Left + size + TextGap;
        var textArea = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height);
        TextRenderer.DrawText(g, Text, Font, textArea, Enabled ? p.Text : p.GrayText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);

        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, textArea, p.Text, BackColor);
    }
}
