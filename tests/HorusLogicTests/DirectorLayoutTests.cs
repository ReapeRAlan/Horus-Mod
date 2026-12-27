using System;
using HorusMod.UI;

internal static class DirectorLayoutTests
{
    public static void Run(Action<string,bool> check)
    {
        foreach(float h in new float[]{320,360,480,559,640,759,820,900,1080,1234})
        foreach(float width in new float[]{360,390,425,510,698})
        {
            var m = new DirectorLayout(width,h);
            float rows = h-m.ContentTop-m.Footer-2-m.Faction-m.Gap-m.Search-m.Categories-m.Results;
            check($"panel {width}x{h} has a full row",rows >= m.Row);
            check($"panel {width}x{h} has room for keyboard focus",width-2*m.Inset-8-m.Search-28 > 190);
        }
        var design = new DirectorLayout(425,1234);
        check("reference layout",design.Row==79 && design.Faction==48 && design.Title==62);
        check("toolbar narrow fallback", DirectorLayout.StripWidth(327)==0 && DirectorLayout.StripWidth(400)==400);
        check("toolbar max", DirectorLayout.StripWidth(1300)==796);
        check("tape wraps", DirectorLayout.WrapTick(-15)==345 && DirectorLayout.WrapTick(375)==15 &&
            DirectorLayout.WrapTick(360)==0);
    }
}
