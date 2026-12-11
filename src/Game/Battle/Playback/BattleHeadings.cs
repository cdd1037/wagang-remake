using System.Collections.Generic;
using Godot;

namespace Wagang.Game;

internal sealed class BattleHeadings(Control parent)
{
    private readonly List<Label> labels = [];
    internal Font Font { get; } = new SystemFont
    {
        FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
        FontWeight = 700
    };
    private int count;

    internal void BeginFrame() => count = 0;

    internal void EndFrame()
    {
        for (int i = count; i < labels.Count; i++) labels[i].Hide();
    }

    internal void Draw(string text,Vector2 top,float width,int size,Color color,
        Color near,Color far,Color? third = null,float scale = 1,float alpha = 1)
    {
        if (count == labels.Count)
        {
            var newLabel = new Label
            {
                Name = $"PresentationHeading{count}",
                HorizontalAlignment = HorizontalAlignment.Center,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                OversamplingWithScale = CanvasItem.OversamplingWithScaleEnum.Enabled,
                LabelSettings = new LabelSettings { Font = Font }
            };
            parent.AddChild(newLabel);
            labels.Add(newLabel);
        }

        var label = labels[count++];
        var settings = label.LabelSettings;
        settings.FontSize = size;
        settings.FontColor = color;
        int shadows = third.HasValue ? 3 : 2;
        if (settings.StackedShadowCount != shadows)
        {
            settings.StackedShadowCount = shadows;
            for (int i=0;i<shadows;i++) settings.SetStackedShadowOffset(i,Vector2.One*(i+1));
        }
        settings.SetStackedShadowColor(0,near);
        settings.SetStackedShadowColor(1,far);
        if (third is {} outer) settings.SetStackedShadowColor(2,outer);
        label.Text = text;
        label.Position = top;
        label.Size = new(width,Font.GetHeight(size));
        label.Scale = Vector2.One*scale;
        label.Modulate = new Color(1,1,1,alpha);
        label.Show();
    }
}
