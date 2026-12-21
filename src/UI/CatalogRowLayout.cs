using System;

namespace HorusMod.UI
{
    // IMGUI consumes MouseDown on the first button hit. Keep the star outside
    // the selection button in the same local coordinates as the scroll view.
    internal readonly struct CatalogRowLayout
    {
        public readonly float SelectionWidth;
        public readonly float FavoriteX;
        public readonly float FavoriteWidth;

        public CatalogRowLayout(float width)
        {
            FavoriteWidth = Math.Min(30f, width);
            FavoriteX = width - FavoriteWidth;
            SelectionWidth = Math.Max(0f, FavoriteX - 2f);
        }
    }
}
