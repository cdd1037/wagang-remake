using Godot;

namespace Wagang.Game;

internal partial class DialogComboBox : OptionButton
{
    public override void _Ready()
    {
        ThemeTypeVariation = "DialogComboField";
        var popup = GetPopup();
        popup.ThemeTypeVariation = "DialogComboList";
        popup.AboutToPopup += () =>
        {
            for (int i = 0; i < ItemCount; i++) popup.SetItemAsRadioCheckable(i,false);
            popup.SetFocusedItem(Selected);
        };
    }

    internal static void Style(Theme theme,Color selection,Color selectedText)
    {
        var field = new StyleBoxFlat { BgColor = Colors.White, BorderColor = Colors.Gray,
            ContentMarginLeft = 3, ContentMarginRight = 2, ContentMarginTop = 0, ContentMarginBottom = 0 };
        field.SetBorderWidthAll(1);
        const string combo = "DialogComboField";
        theme.SetTypeVariation(combo,"OptionButton");
        foreach (string state in new[]{"normal","hover","pressed","hover_pressed","disabled"})
            theme.SetStylebox(state,combo,field);
        theme.SetConstant("modulate_arrow",combo,0);
        theme.SetConstant("arrow_margin",combo,2);
        theme.SetIcon("arrow",combo,ArrowButton());

        const string list = "DialogComboList";
        theme.SetTypeVariation(list,"PopupMenu");
        var panel = new StyleBoxFlat { BgColor = Colors.White, BorderColor = Colors.Gray };
        panel.SetBorderWidthAll(1);
        theme.SetStylebox("panel",list,panel);
        theme.SetStylebox("hover",list,new StyleBoxFlat { BgColor = selection });
        theme.SetColor("font_color",list,Colors.Black);
        theme.SetColor("font_hover_color",list,selectedText);
        theme.SetConstant("v_separation",list,0);
        theme.SetConstant("item_start_padding",list,2);
        theme.SetConstant("item_end_padding",list,2);
    }

    private static Texture2D ArrowButton()
    {
        using var image = Image.CreateEmpty(15,15,false,Image.Format.Rgb8);
        image.Fill(Color.Color8(224,224,224));
        for (int i=0; i<15; i++)
        {
            image.SetPixel(i,0,Colors.White);
            image.SetPixel(0,i,Colors.White);
            image.SetPixel(i,14,Colors.Gray);
            image.SetPixel(14,i,Colors.Gray);
        }
        for (int row=0; row<4; row++)
        for (int x=4+row; x<=10-row; x++)
            image.SetPixel(x,6+row,Colors.Black);
        return ImageTexture.CreateFromImage(image);
    }
}
