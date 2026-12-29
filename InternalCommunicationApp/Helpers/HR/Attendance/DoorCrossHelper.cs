using InternalCommunicationApp.Models.HR.Attendance;    // track and rule models
using OpenCvSharp;                                      // Point2f and Size
namespace InternalCommunicationApp.Helpers.HR.Attendance;

public static class DoorCrossHelper
{
    public static string? Check(FaceTrackModel t, Size frame, IReadOnlyList<DoorRuleModel> rules, TimeOnly time)
    {
        if (t.Missed > 0) return null;                  // face not visible in this frame
        var p = new Point2f((t.Box.X + t.Box.Width / 2f) / frame.Width,     // centre x, 0 to 1
                            (t.Box.Y + t.Box.Height / 2f) / frame.Height);  // centre y, 0 to 1
        var last = t.LastPoint;                         // where the face was before
        t.LastPoint = p;                                // remember for the next frame
        if (last is null) return null;                  // first sighting

        foreach (var r in rules)                        // test each door rule
        {
            if (time < r.From || time >= r.To) continue;                // outside its time window
            var before = Side(r.A, r.B, last.Value) > 0;                // side before moving
            var after = Side(r.A, r.B, p) > 0;                          // side after moving
            if (before == after || after != r.ToPositive) continue;     // no crossing, or wrong way
            if (Side(last.Value, p, r.A) * Side(last.Value, p, r.B) > 0) continue; // passed beyond the line's ends
            return r.Action;                            // valid crossing
        }
        return null;                                    // nothing to do
    }

    // positive or negative tells which side of line a-b the point p is on
    private static float Side(Point2f a, Point2f b, Point2f p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
}