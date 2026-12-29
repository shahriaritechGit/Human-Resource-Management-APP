using InternalCommunicationApp.Models.HR.Attendance;    // track and rule models
using OpenCvSharp;                                      // camera and drawing
namespace InternalCommunicationApp.Helpers.HR.Attendance;

public static class CameraPreviewHelper                 // test window only
{
    public static void Run()
    {
        using var helper = new FaceMatchHelper(Path.Combine(AppContext.BaseDirectory, "AiModels"));
        using var liveness = new LivenessHelper(Path.Combine(AppContext.BaseDirectory, "AiModels")); // load once
        var people = new Dictionary<string, Mat>();     // name -> embedding, computed once
        foreach (var file in Directory.GetFiles("Employees", "*.jpg"))
        {
            var feature = helper.Embed(File.ReadAllBytes(file));                   // read the photo
            if (feature is not null) people[Path.GetFileNameWithoutExtension(file)] = feature;
            else Console.WriteLine($"Skipped {file}: needs exactly one face");     // bad photo
        }

        Point2f top = new(0.5f, 0f), bottom = new(0.5f, 1f);   // door line in the middle
        DoorRuleModel[] rules =
        {
            new(top, bottom, true, TimeOnly.MinValue, TimeOnly.MaxValue, "IN"),   // moving left in picture
            new(top, bottom, false, TimeOnly.MinValue, TimeOnly.MaxValue, "OUT")  // moving right in picture
        };

        var tracker = new FaceTrackHelper();            // follows each face
        using var camera = new VideoCapture(0);         // laptop camera
        camera.Set(VideoCaptureProperties.FrameWidth, 1280);   // ask for HD width
        camera.Set(VideoCaptureProperties.FrameHeight, 720);   // ask for HD height
        using var frame = new Mat();                    // reused to save RAM

        for (var n = 0; camera.Read(frame) && !frame.Empty(); n++)   // one pass per frame
        {
            var tracks = tracker.Update(helper.DetectBoxes(frame));  // detect and track
            var time = TimeOnly.FromDateTime(DateTime.Now);          // current time

            foreach (var t in tracks.Where(t => t.Missed == 0))      // recognise before drawing
            {
                t.Status = DoorCrossHelper.Check(t, frame.Size(), rules, time) ?? t.Status; // IN/OUT
                if (t.Name == "Unknown" && n % 10 == 0)              // retry now and then to save CPU
                    t.Name = helper.Identify(frame, t.Box, people);
                if (n >= 30 && n % 3 == 0 && t.Box.Width >= 100)                        // skip the first frames while the camera adjusts
                {
                    var score = liveness.RealScore(frame, t.Box); // score for this frame
                    if (t.LiveCount == 5) t.LiveSum *= 0.9;       // full: fade out older scores
                    else t.LiveCount++;                           // still collecting the first five
                    t.LiveSum += score;                           // add the new score
                }
            }

            foreach (var t in tracks.Where(t => t.Missed == 0))      // draw the results
            {
                var live = t.LiveCount >= 5 ? (t.LiveSum / t.LiveCount >= 0.6 ? "REAL" : "FAKE")  // enough checks done
                        : t.Box.Width < 100 ? "TOO FAR" : "checking";
                var color = t.Name != "Unknown" && live == "REAL" ? Scalar.LimeGreen : Scalar.Red;          // both must pass
                Cv2.Rectangle(frame, t.Box, color, 2);               // bounding box
                var score = t.LiveCount > 0 ? t.LiveSum / t.LiveCount : 0;   // average real score, 0 to 1
                Cv2.PutText(frame, $"{t.Name} {live} {score:F2} w={t.Box.Width} {t.Status}",   // verdict, score, face width
                            new Point(t.Box.X, t.Box.Y - 8),                 // just above the box
                            HersheyFonts.HersheySimplex, 0.6, color, 2);     // same style as before
            }

            Cv2.Line(frame, new Point(frame.Width / 2, 0), new Point(frame.Width / 2, frame.Height), Scalar.Yellow, 1);
            Cv2.ImShow("Attendance", frame);            // live window
            if (Cv2.WaitKey(1) == 27) break;            // press Esc to close
            if (Cv2.GetWindowProperty("Attendance", WindowPropertyFlags.Visible) < 1) break; // X clicked: stop the loop
        }
        Cv2.DestroyAllWindows();                        // close the window
        foreach (var feature in people.Values) feature.Dispose();     // free memory
    }
}