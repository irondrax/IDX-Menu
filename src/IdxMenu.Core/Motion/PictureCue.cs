namespace IdxMenu.Core.Motion;

/// <summary>
/// When the live pictures of a growing window are seen. Windows shows a change of them at once, but what the window
/// draws itself only some frames later, and how many varies. So they never move together: the pictures come when the
/// frame has stood at its place for a moment, and are gone before it moves again.
/// </summary>
public struct PictureCue
{
    private const double FadeIn = 0.11, FadeOut = 0.06;
    /// <summary>What was drawn last is on the screen by then. Both: a busy PC draws fewer frames.</summary>
    private const double Moment = 0.04;
    private const int Rounds = 3;
    /// <summary>Less than the space between a picture and the border of the window.</summary>
    private const double Near = 8;

    private double _stood;
    private int _rounds;

    public double Opacity { get; private set; }

    /// <summary>Whether the frame leaves room for the pictures at their final place.</summary>
    public static bool HasRoom(GrowthFrame frame, double width, double height)
    {
        var a = frame.Area;
        return a.X <= Near && a.Y <= Near && width - a.Right <= Near && height - a.Bottom <= Near;
    }

    /// <summary>Other pictures, or other places for them: they have to wait again.</summary>
    public void Restart() => this = default;

    /// <param name="room">See <see cref="HasRoom"/>, for what was drawn before this.</param>
    public void Open(bool room, double seconds)
    {
        if (!room)
        {
            Restart();
            return;
        }
        if (_rounds < Rounds || _stood < Moment)
        {
            _rounds++;
            _stood += seconds;
            return;
        }
        Opacity = Math.Min(1, Opacity + seconds / FadeIn);
    }

    /// <returns>True when nothing is seen of them any more and the frame may move.</returns>
    public bool Close(double seconds)
    {
        if (Opacity <= 0)
        {
            Restart();
            return true;
        }
        Opacity = Math.Max(0, Opacity - seconds / FadeOut);
        return false;
    }
}
