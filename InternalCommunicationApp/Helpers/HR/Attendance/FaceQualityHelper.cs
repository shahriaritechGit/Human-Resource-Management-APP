using OpenCvSharp;                                       // Mat type
namespace InternalCommunicationApp.Helpers.HR.Attendance;

public static class FaceQualityHelper                    // no stored state, no extra objects
{
    // faces = YuNet output, r = face row, the two limits come from that camera's settings
    public static bool IsUsable(Mat faces, int r, int minWidth = 80, double maxTurn = 0.35)
    {
        if (faces.At<float>(r, 2) < minWidth) return false;  // face is too small
        var eye1 = faces.At<float>(r, 4);                    // x of one eye
        var eye2 = faces.At<float>(r, 6);                    // x of the other eye
        var nose = faces.At<float>(r, 8);                    // x of the nose tip
        var gap = Math.Abs(eye2 - eye1);                     // distance between eyes, sideways
        if (gap < 1) return false;                           // full side view
        var turn = Math.Abs(nose - (eye1 + eye2) / 2) / gap; // 0 means facing the camera
        return turn <= maxTurn;                              // reject strongly turned heads
    }
}