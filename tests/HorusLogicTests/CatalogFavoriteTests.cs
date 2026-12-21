using System;
using HorusMod.UI;

internal static class CatalogFavoriteTests
{
    public static void Run(Action<string, bool> check)
    {
        foreach (float scale in new[] { 1f, 1.5f })
        {
            // MouseDown is consumed by the first hit in IMGUI. Test every physical
            // pixel of the original star across standard and fractional row widths.
            bool starOnly = true;
            bool rowOnly = true;
            foreach (float width in new[] { 304f, 374f, 388.5f })
            {
                var layout = new CatalogRowLayout(width);
                for (int pixel = 0; pixel < width * scale; pixel++)
                {
                    float x = pixel / scale;
                    bool select = x < layout.SelectionWidth;
                    bool favorite = x >= layout.FavoriteX && x < layout.FavoriteX + layout.FavoriteWidth;
                    if (x >= width - 28f && x < width - 3f) starOnly &= favorite && !select;
                    if (x < width - 32f) rowOnly &= select && !favorite;
                    starOnly &= !(select && favorite);
                }
            }
            check($"catalog star never arms the unit at UI scale {scale}", starOnly);
            check($"catalog name and cost select without favoriting at UI scale {scale}", rowOnly);
        }

        var narrow = new CatalogRowLayout(1f);
        check("catalog buttons stay in bounds during the narrow layout pass",
            narrow.SelectionWidth == 0f && narrow.FavoriteX == 0f && narrow.FavoriteWidth == 1f);
    }
}
