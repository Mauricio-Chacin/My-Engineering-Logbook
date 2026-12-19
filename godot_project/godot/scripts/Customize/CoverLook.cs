using System.Collections.Generic;
using System.IO;
using Godot;
using MyEngineeringLogbook.Logbook.Book;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// The paint layers of both covers (one transparent picture per cover, where
/// brush strokes and bucket fills go), plus helpers that put a whole
/// <see cref="LogbookLook"/> onto the 3D book.
/// </summary>
public class CoverPaint
{
    public const int W = 512, H = 720;           // paint picture size (stretched over the cover)
    public readonly Image[] Images = new Image[2];
    public readonly ImageTexture[] Textures = new ImageTexture[2];

    private static string FileOf(int side) => ProjectSettings.GlobalizePath($"user://logbook/cover_{(side == 0 ? "front" : "back")}.png");

    public static CoverPaint Load()
    {
        var p = new CoverPaint();
        for (int s = 0; s < 2; s++)
        {
            Image img = File.Exists(FileOf(s)) ? Image.LoadFromFile(FileOf(s)) : null;
            if (img == null || img.GetWidth() != W || img.GetHeight() != H)
                img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);   // all transparent
            img.Convert(Image.Format.Rgba8);
            p.Images[s] = img;
            p.Textures[s] = ImageTexture.CreateFromImage(img);
        }
        return p;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FileOf(0))!);
        for (int s = 0; s < 2; s++) Images[s].SavePng(FileOf(s));
    }

    /// <summary>Copies the pictures of another CoverPaint (for Done / cancel).</summary>
    public void CopyFrom(CoverPaint o)
    {
        for (int s = 0; s < 2; s++)
        {
            Images[s].CopyFrom(o.Images[s]);
            Textures[s].Update(Images[s]);
        }
    }

    public CoverPaint Clone()
    {
        var c = new CoverPaint();
        for (int s = 0; s < 2; s++)
        {
            c.Images[s] = (Image)Images[s].Duplicate();
            c.Textures[s] = ImageTexture.CreateFromImage(c.Images[s]);
        }
        return c;
    }
}

public static class CoverLook
{
    /// <summary>Puts color, paint, material and stickers of a look onto the book.</summary>
    public static void Apply(BookRig book, LogbookLook look, CoverPaint paint)
    {
        for (int side = 0; side < 2; side++)
        {
            CoverSkin skin = book.Skin(side);
            skin.SetBaseColor(new Color(side == 0 ? look.FrontColor : look.BackColor));
            skin.SetPaint(paint.Textures[side]);
            var (grain, strength, tiles) = Materials.Grain(look.Cover);
            skin.SetGrain(grain, strength, tiles * new Vector2(look.WidthCm / 15f, look.HeightCm / 21f));
            skin.SetFinish(look.Cover == "leather" ? 1f : 0f, look.Cover == "vinyl" ? 1f : 0f,
                           new Vector2(look.WidthCm, look.HeightCm), look.CornerMm / 10f);
            var specs = new List<CoverSkin.StickerSpec>();
            foreach (CoverSticker s in look.Stickers)
                if (s.Side == side)
                    specs.Add(new CoverSkin.StickerSpec(Stickers.Texture(s.Id), s.U, s.V, s.SizeCm, s.Rotation, s.Text));
            skin.SetStickers(specs);
        }
    }
}
