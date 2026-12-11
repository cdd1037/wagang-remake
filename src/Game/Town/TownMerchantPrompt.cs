using System;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private async Task<int> AskTownTrade(Window owner,TownShop shop,StoredItem piece,int price,int? maximum = null)
    {
        string name = OfficerData.ItemName(piece.Id);
        string action = shop.Buying ? "买进" : "卖出";
        bool stacked = maximum is not null;
        int quantity = maximum == 0 ? 0 : 1;
        if (stacked && shop.Buying && shop.Held(piece.Id) >= 99)
        {
            await ShowTownMerchantNotice(owner,shop,$"仓库里还有很多{name}。\n没有必要再买。");
            return 0;
        }
        string Quote()
        {
            if (!stacked)
            {
                if (shop.Buying) return $"{name}的价格是{price}。\n要买进吗？";
                return shop.World.ItemSlot(piece.Id) < 2 ? $"Lv.{piece.Level,2}的{name}可卖{price}。\n要卖掉吗？"
                    : $"{name}的价格为{price}。\n要卖掉吗？";
            }
            if (quantity == 0) return $"{name}一个{price}。\n要{(shop.Buying ? "买" : "卖")}多少？";
            long total = (long)quantity*price;
            return shop.Buying ? $"{quantity}个{name}需要{total}。\n要买进吗？"
                : $"{quantity}个{name}可卖{total}。\n要卖掉吗？";
        }

        if (!stacked && !UsesTownMerchantSpeech)
            return await Dialog(action,Quote(),confirm:true,owner:owner) ? 1 : 0;

        var main = GetWindow();
        var workArea = WindowLayout.WorkArea(main);
        var (banner,speech) = OpenTownMerchantSpeech(owner,shop,Quote);
        try
        {
            var done = new TaskCompletionSource<int>();
            void Accept() { if (quantity > 0) done.TrySetResult(quantity); }
            void Cancel() => done.TrySetResult(0);
            var window = new Window { Visible = false,Exclusive = true };
            banner.AddChild(window);
            var layout = chromeArt!.Layout(stacked ? 320 : 346,decorate:false);
            layout.SetUpWindow(window,Theme,center:false);
            var accept = layout.Button(1,Accept,stacked ? action : null);
            layout.Button(2,Cancel);
            void UpdateQuote(int value)
            {
                quantity = value;
                speech.QueueRedraw();
            }
            var count = maximum is int limit ? AddTownQuantity(layout,accept,action,limit,UpdateQuote,Accept) : null;
            window.CloseRequested += Cancel;
            window.WindowInput += input =>
            {
                if (!input.IsActionPressed("ui_cancel")) return;
                window.SetInputAsHandled();
                Cancel();
            };

            // 0x46DB60 centers on the main frame, with the merchant's bottom as the minimum Y.
            var center = WindowLayout.Frame(main).GetCenter();
            var size = WindowLayout.ClientSize(window,main,workArea);
            var at = center-size/2;
            at.Y = Math.Max(at.Y,WindowLayout.Frame(banner).End.Y);
            window.Popup(new Rect2I(at,size));
            WindowLayout.PlaceFrame(window,at,workArea);
            if (count == null) accept.GrabFocus();
            else { count.GrabFocus(); count.SelectAll(); }
            try { return await done.Task; }
            finally { window.Hide(); }
        }
        finally
        {
            banner.Hide();
            banner.QueueFree();
        }
    }

    private bool UsesTownMerchantSpeech => currentView == GameView.Story && storyScene?.TownToolbar == true;

    private async Task ShowTownMerchantNotice(Window owner,TownShop shop,string message)
    {
        if (!UsesTownMerchantSpeech)
        {
            await Dialog(shop.Buying ? "买进" : "卖出",message,owner:owner);
            return;
        }

        var (banner,_) = OpenTownMerchantSpeech(owner,shop,() => message);
        var done = new TaskCompletionSource();
        banner.CloseRequested += () => done.TrySetResult();
        banner.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel") && !input.IsActionPressed("ui_accept")
                && input is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: false }) return;
            banner.SetInputAsHandled();
            done.TrySetResult();
        };
        try { await done.Task; }
        finally { banner.Hide(); banner.QueueFree(); }
    }

    private (Window Banner,Control Speech) OpenTownMerchantSpeech(Window owner,TownShop shop,Func<string> quote)
    {
        var banner = new Window
        {
            Name = "MerchantSpeech", Visible = false, ForceNative = true, Borderless = true, Transient = true,
            Exclusive = true, Unresizable = true, Transparent = true, TransparentBg = true, ContentScaleSize = new(456,120),
            ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems
        };
        owner.AddChild(banner);
        // 0x46D8E6 makes the merchant surface transparent outside the portrait and speech plate.
        var speech = new Control { TextureFilter = TextureFilterEnum.Nearest };
        banner.AddChild(speech);
        speech.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var world = shop.World;
        string speaker = shop.Merchant < 1024 ? world.PersonDisplayName(shop.Merchant) : "";
        var portrait = speaker.Length > 0 ? FaceTexture(world.Portrait(shop.Merchant)) : null;
        speech.Draw += () => messages.DrawMerchantDialogue(speech,portrait,speaker,quote());

        // 0x46D749 anchors the speech window in the main client, below the town toolbar.
        var main = GetWindow();
        var workArea = WindowLayout.WorkArea(main);
        var anchor = new Vector2(16,56+GetNode<Control>("MenuBar").Size.Y);
        var start = main.Position+(Vector2I)(main.GetStretchTransform()*anchor).Round();
        banner.Popup(new Rect2I(start,WindowLayout.ClientSize(banner,main,workArea)));
        WindowLayout.PlaceFrame(banner,start,workArea);
        return (banner,speech);
    }

    private static LineEdit AddTownQuantity(DialogLayout layout,Button accept,string action,int limit,
        Action<int> changed,Action submit)
    {
        layout.Text(1436,$"{action}数({Math.Min(1,limit)} - {limit})∶",align:HorizontalAlignment.Center);
        var count = new LineEdit { Alignment = HorizontalAlignment.Right };
        var background = new StyleBoxFlat { BgColor = Colors.White,BorderColor = Colors.Gray,
            ContentMarginLeft = 5,ContentMarginRight = 6 };
        background.SetBorderWidthAll(1);
        count.AddThemeStyleboxOverride("normal",background);
        count.AddThemeStyleboxOverride("focus",new StyleBoxEmpty());
        count.AddThemeColorOverride("font_color",Colors.Black);
        count.AddThemeColorOverride("caret_color",Colors.Black);
        count.AddThemeConstantOverride("minimum_character_width",3);
        layout.Place(layout.Bounds(1437),count);

        var bounds = layout.Bounds(1438);
        var up = layout.Place(bounds with { Height = 8 },new Button { Text = "▴",FocusMode = Control.FocusModeEnum.None });
        var down = layout.Place(bounds with { Y = (short)(bounds.Y+8),Height = 8 },
            new Button { Text = "▾",FocusMode = Control.FocusModeEnum.None });
        up.AddThemeFontSizeOverride("font_size",10);
        down.AddThemeFontSizeOverride("font_size",10);
        int quantity = 0;
        void SetQuantity(int value)
        {
            quantity = value;
            string text = value == 0 ? "" : value.ToString();
            if (count.Text != text)
            {
                count.Text = text;
                count.CaretColumn = text.Length;
            }
            accept.Disabled = down.Disabled = value == 0;
            up.Disabled = value >= limit;
            changed(value);
        }
        void Step(int direction) => SetQuantity(Math.Clamp(quantity+direction,0,limit));
        count.TextChanged += text => SetQuantity(NormalizeTownQuantity(text,limit));
        count.TextSubmitted += _ => submit();
        up.Pressed += () => Step(1);
        down.Pressed += () => Step(-1);
        count.GuiInput += input =>
        {
            if (input.IsActionPressed("ui_up")) { count.AcceptEvent(); Step(1); }
            else if (input.IsActionPressed("ui_down")) { count.AcceptEvent(); Step(-1); }
        };
        SetQuantity(Math.Min(1,limit));
        return count;
    }

    private static int NormalizeTownQuantity(string text,int limit)
    {
        if (limit <= 0 || !uint.TryParse(text,out uint typed)) return 0;
        // 0x46E1AC keeps the low decimal digits, then subtracts the highest place until within range.
        int place = limit >= 100 ? 100 : limit >= 10 ? 10 : 1;
        int value = (int)(typed % (10*place));
        while (value > limit) value -= place;
        return value;
    }
}
