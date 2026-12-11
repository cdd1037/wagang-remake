using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal sealed class InterfaceArt
{
    private readonly string directory;
    private NativeBitmapArchive? portraits;
    public NativeBitmapArchive Portraits => portraits ??= new(OriginalFiles.Resolve(directory,"sge.wa"));
    public NativeResources Engine { get; }
    internal NativeResources CommandIcons => field ??= new(OriginalFiles.Resolve(directory,"CmdIcon.dll"));
    internal NativeResources ItemIcons => field ??= new(OriginalFiles.Resolve(directory,"Itemicon.dll"));
    internal NativeResources StrategyIcons => field ??= new(OriginalFiles.Resolve(directory,"Mgcicon.dll"));
    public StoryGraphics Graphics { get; }
    public Texture2D? Toolbar { get; }
    public Texture2D? ApplicationIcon { get; }
    private Texture2D?[]? inventoryTabIcons;

    internal Texture2D? InventoryTabIcon(int tab)
    {
        if (inventoryTabIcons == null)
        {
            // 0x472281 selects entries 0 and 2 from the command image list.
            inventoryTabIcons = [OriginalArt.Bitmap(CommandIcons.Read(2,100),keyIndexZero:true),
                OriginalArt.Bitmap(CommandIcons.Read(2,102),keyIndexZero:true)];
        }
        return inventoryTabIcons[tab];
    }

    public InterfaceArt(string directory)
    {
        this.directory = directory;
        Graphics = new StoryGraphics(directory);
        Engine = new NativeResources(OriginalFiles.Resolve(directory, "wagan.wa"));
        // The main and SmallMap window classes both register RT_GROUP_ICON 137.
        var iconGroup = Engine.Read(14,137);
        if (iconGroup is { Length: >= 20 })
        {
            int icon = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(iconGroup.AsSpan(18));
            ApplicationIcon = OriginalArt.Bitmap(Engine.Read(3,icon),icon:true);
        }
        Toolbar = OriginalArt.Bitmap(Engine.Read(2,302));
    }

    private readonly Dictionary<int,DialogTemplate> templates = [];
    public DialogLayout Layout(int id,bool decorate = true)
    {
        if (!templates.TryGetValue(id,out var template))
            templates[id] = template = new DialogTemplate(Engine.Read(5,id) ??
                throw new InvalidDataException($"原版缺少对话框 {id}。"));
        // MapDialogRect base units at 96 DPI for templates that use SimSun instead of YaHei.
        Vector2? unit = id switch
        {
            236 => new Vector2(6f/4,11f/8),
            346 => new Vector2(6f/4,12f/8),
            _ => null
        };
        var layout = new DialogLayout(template,decorate,unit:unit);
        if (decorate)
        foreach (var item in template.Items)
        {
            if (item.Class != "#130" || item.Caption != "#137") continue;
            layout.Place(item.Rect,new TextureRect { Texture = ApplicationIcon,MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        }
        return layout;
    }
}
