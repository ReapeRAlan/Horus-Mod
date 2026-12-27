using System;

namespace HorusMod.UI
{
    // Logical pixels, after the Horus UI scale. Rows always leave space for
    // a complete hit target even on a 320 px tall, manually resized window.
    internal readonly struct DirectorLayout
    {
        public readonly bool Compact, Wide;
        public readonly float Title, Tabs, Footer, Inset, Faction, Search, Categories, Results, Row;
        public DirectorLayout(float width, float height)
        {
            Compact = height < 640;
            Wide = width >= 395 && height >= 820;
            Title = Compact ? 36 : Wide ? 62 : 46;
            Tabs = Compact ? 31 : Wide ? 57 : 40;
            Footer = Compact ? 29 : Wide ? 48 : 38;
            Inset = Wide ? 13 : 8;
            Faction = Compact ? 30 : Wide ? 48 : 37;
            Search = Compact ? 30 : Wide ? 45 : 36;
            Categories = Compact ? 28 : Wide ? 48 : 33;
            Results = Compact ? 30 : Wide ? 52 : 36;
            Row = Compact ? 47 : Wide ? 79 : 59;
        }
        public float ContentTop => Title + Tabs + (Compact ? 4 : Inset);
        public float Gap => Compact ? 3 : Wide ? 12 : 7;
        public static int WrapTick(int value) => (value % 360 + 360) % 360;
        public static float StripWidth(float available) => available >= 328 ? Math.Min(796, available) : 0f;
    }
}
