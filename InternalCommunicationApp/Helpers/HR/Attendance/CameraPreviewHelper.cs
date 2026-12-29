using InternalCommunicationApp.Models.HR.Attendance;    // track and rule models
using OpenCvSharp;                                      // camera and drawing
namespace InternalCommunicationApp.Helpers.HR.Attendance;

public static class CameraPreviewHelper                 // test window only
{
    public static void Run()
    {
        using var helper = new FaceMatchHelper(Path.Combine(AppContext.BaseDirectory, "AiModels"));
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
            }

            foreach (var t in tracks.Where(t => t.Missed == 0))      // draw the results
            {
                var color = t.Name == "Unknown" ? Scalar.Red : Scalar.LimeGreen;
                Cv2.Rectangle(frame, t.Box, color, 2);               // bounding box
                Cv2.PutText(frame, $"{t.Name} #{t.Id} {t.Status}", new Point(t.Box.X, t.Box.Y - 8),
                            HersheyFonts.HersheySimplex, 0.6, color, 2);      // label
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