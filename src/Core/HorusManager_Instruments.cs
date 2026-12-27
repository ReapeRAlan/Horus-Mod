using HorusMod.UI;
using HorusMod.Interaction;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        // Decorative HUD, no pointer capture above the world.
        private void DrawDirectorInstruments()
        {
            if (Event.current.type != EventType.Repaint || DynamicMap.mapMaximized ||
                CameraStateManager.i == null || inputRouter.PatrolPlanning ||
                inputRouter.GroupOrderTargetMode != HorusGroupOrderTargetMode.None) return;
            float width = Screen.width / HorusTheme.UiScale;
            Rect panel = HorusWindowRoot.Collapsed ? ReopenRect : windowRect;
            Rect badge = new Rect(width - 238,14,222,43);
            if (!panel.Overlaps(badge))
            {
                GUI.Box(badge,GUIContent.none,HorusTheme.MenuPanel);
                DirectorArt.Draw(Mark.Eye,new Rect(badge.x+16,badge.y+11,21,21),HorusTheme.TextHi);
                string mode = flightGuard != null ? FlightTag : Following ? "Following" : "Free camera";
                GUI.Label(new Rect(badge.x+50,badge.y,116,43),mode,HorusTheme.Secondary);
                GUI.Box(new Rect(badge.xMax-54,badge.y+9,40,25),GUIContent.none,HorusTheme.Frame);
                GUI.Label(new Rect(badge.xMax-54,badge.y+9,40,25),
                    HorusPlugin.HotkeyToggleUI.Value.ToString(),HorusTheme.Center);
            }
            float cx = width*.56f;
            float room = Mathf.Min(cx - (panel.y>60 ? 0 : panel.xMax) - 20,badge.x-cx-20);
            int side = Mathf.Min(5,Mathf.FloorToInt(room/54f)-1);
            if (side < 2) return;
            float heading = CameraStateManager.i.transform.eulerAngles.y;
            int nearest = Mathf.RoundToInt(heading / 15f)*15;
            for (int i=-side;i<=side;i++)
            {
                int tick = nearest+i*15;
                float x = cx+(tick-heading)*3.6f;
                int value = DirectorLayout.WrapTick(tick);
                string label = value==0 ? "N" : value==90 ? "E" : value==180 ? "S" : value==270 ? "W" : value.ToString("000");
                GUI.DrawTexture(new Rect(x,16,1,10),HorusTheme.Pixel(HorusTheme.TextHi));
                GUI.Label(new Rect(x-23,30,48,19),label,HorusTheme.Sky);
                GUI.Label(new Rect(x-24,29,48,19),label,HorusTheme.Center);
            }
            DirectorArt.Draw(Mark.Tick,new Rect(cx-9,12,18,18),HorusTheme.TextHi);
        }
    }
}
