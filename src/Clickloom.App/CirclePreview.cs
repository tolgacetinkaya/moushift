using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Clickloom.Core;

namespace Clickloom.App;

/// <summary>A non-executing view of the selected profile's real Circle, using native Fluent icons.</summary>
public sealed class CirclePreview : Canvas
{
    public CirclePreview() { Width = 392; Height = 342; }

    internal void SetSlots(IReadOnlyList<RingSlot> slots, CircleColors colors)
    {
        Children.Clear();
        for (int i = 0; i < Math.Min(slots.Count, 8); i++)
        {
            var slot = slots[i];
            double angle = (-90 + i * 45) * Math.PI / 180;
            double x = 196 + Math.Cos(angle) * 131, y = 155 + Math.Sin(angle) * 118;
            var ink = CircleVisuals.GlyphInk(colors, CircleVisuals.Empty(slot));
            var glyph = CircleVisuals.IconVisual(CircleVisuals.Icon(slot), 20, ink);
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            var button = new Border { CornerRadius = new(25), BorderThickness = new(1),
                BorderBrush = ThemeManager.Brush("CircleGlassEdge"), Background = CircleVisuals.Glass(colors),
                Child = glyph };
            var node = CircleVisuals.WithOutline(slot, button, false, colors);
            node.Width = node.Height = 48;
            SetLeft(node, x - 24); SetTop(node, y - 24); Children.Add(node);
            string label = CircleVisuals.Empty(slot) ? "Empty" : slot.Name;
            var caption = new TextBlock { Text = label, Width = 110, TextAlignment = TextAlignment.Center,
                FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = label };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            SetLeft(caption, x - 55); SetTop(caption, y + 26); Children.Add(caption);
        }
        var center = new BrandMark { Width = 35, Height = 35 };
        center.SetResourceReference(BrandMark.ForegroundProperty, "Accent");
        SetLeft(center, 178.5); SetTop(center, 137.5); Children.Add(center);
    }
}
