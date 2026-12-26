namespace HorusMod.Interaction
{
    /// <summary>
    /// Pure RMB gesture policy shared by the world and map input paths.
    /// A stationary press remains a click no matter how long it is held; only
    /// deliberate pointer movement converts it into camera look.
    /// </summary>
    public static class RmbGestureClassifier
    {
        public const float DragThresholdPixels = 10f;

        public static bool IsDrag(float deltaX, float deltaY)
        {
            return deltaX * deltaX + deltaY * deltaY > DragThresholdPixels * DragThresholdPixels;
        }
    }

    // One owner for the entire press. A drag remains a drag if the pointer
    // returns to its origin or the cursor lock recentres it before release.
    internal sealed class RightGesture
    {
        internal bool Tracking { get; private set; }
        internal bool Dragging { get; private set; }

        internal void Begin(bool blocked)
        {
            Tracking = !blocked;
            Dragging = false;
        }

        internal void Move(float dx, float dy)
        {
            if (Tracking && RmbGestureClassifier.IsDrag(dx, dy)) Dragging = true;
        }

        internal bool Release(float dx, float dy, bool blocked)
        {
            Move(dx, dy);
            bool clicked = Tracking && !Dragging && !blocked;
            Reset();
            return clicked;
        }

        internal void Reset() => Tracking = Dragging = false;
    }
}
