using HumanResourceMgt.Models.HR.Attendance;    // track and rule models
using InternalCommunicationApp.Models.HR.Attendance;
using OpenCvSharp;                                      // camera and drawing
using System.Text.Json;
namespace HumanResourceMgt.Helpers.HR.Attendance;

public static class CameraPreviewHelper                 // test window only
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> lastPunch = new(); // shared by cameras

    public static void RunAll()                              // starts every enabled camera
    {
        var models = Path.Combine(AppContext.BaseDirectory, "AiModels");
        using var helper = new FaceMatchHelper(models);      // loaded once
        using var liveness = new LivenessHelper(models);     // loaded once
        var people = new Dictionary<string, Mat>();          // employee embeddings
        Directory.CreateDirectory("Employees");              // avoid a missing-folder crash
        foreach (var file in Directory.GetFiles("Employees", "*.jpg"))
            if (helper.Embed(File.ReadAllBytes(file)) is { } feature)
                people[Path.GetFileNameWithoutExtension(file)] = feature;

        var cameras = JsonSerializer.Deserialize<List<CameraConfigModel>>(File.ReadAllText("cameras.json"),
            new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip })!;
        using var stop = new CancellationTokenSource();      // closes all cameras together
        var threads = cameras.Where(c => c.Enabled)
            .Select(c => new Thread(() => Run(c, helper, liveness, people, stop))).ToList();
        threads.ForEach(t => t.Start());                     // run in parallel
        threads.ForEach(t => t.Join());                      // wait until all stop
        foreach (var f in people.Values) f.Dispose();        // free memory
    }
    private static void Run(CameraConfigModel cam, FaceMatchHelper helper, LivenessHelper liveness,   // camera ar shared model
                        Dictionary<string, Mat> people, CancellationTokenSource stop)
    {

        var rules = DoorConfigHelper.Load("doors.json", cam.Name);    // load doors
        var stamp = File.GetLastWriteTimeUtc("doors.json");           // remember the file's save time

        var tracker = new FaceTrackHelper();                    // follows each face
        using var camera = int.TryParse(cam.Source, out var index) ? new VideoCapture(index) : new VideoCapture(cam.Source);                 //  camera
        camera.Set(VideoCaptureProperties.FrameWidth, 1280);   // ask for HD width
        camera.Set(VideoCaptureProperties.FrameHeight, 720);   // ask for HD height
        using var frame = new Mat();                            // reused to save RAM

        for (var n = 0; !stop.IsCancellationRequested; n++)       // until any window is closed
        {
            if (!camera.Read(frame) || frame.Empty())             // camera lost or not ready
            {
                Thread.Sleep(2000);                               // wait before retrying
                if (int.TryParse(cam.Source, out var i)) camera.Open(i); else camera.Open(cam.Source);
                continue;                                         // try the next frame
            }

            var tracks = tracker.Update(helper.DetectBoxes(frame));  // detect and track
            var time = TimeOnly.FromDateTime(DateTime.Now);          // current time
            if (n % 30 == 0 && File.GetLastWriteTimeUtc("doors.json") != stamp)   // was the file edited?
            {
                try                                                               // a bad edit must not stop the camera
                {
                    rules = DoorConfigHelper.Load("doors.json", "cam.Name");        // reload
                    stamp = File.GetLastWriteTimeUtc("doors.json");               // mark as loaded
                }
                catch (Exception ex) { Console.WriteLine($"doors.json: {ex.Message}"); } // keep old rules
            }

            foreach (var t in tracks.Where(t => t.Missed == 0))      // recognise before drawing
            {
                t.Status = DoorCrossHelper.Check(t, frame.Size(), rules, time) ?? t.Status; // IN/OUT
                if (t.Name == "Unknown" && n % 10 == 0)              // retry now and then to save CPU
                    t.Name = helper.Identify(frame, t.Box, people);
                if (n >= 30 && n % 3 == 0 && t.Box.Width >= cam.MinFaceWidth)                        // skip the first frames while the camera adjusts
                {
                    var score = liveness.RealScore(frame, t.Box); // score for this frame
                    if (t.LiveCount == 5) t.LiveSum *= 0.8;       // full: fade out older scores
                    else t.LiveCount++;                           // still collecting the first five
                    t.LiveSum += score;                           // add the new score
                }
            }

            foreach (var t in tracks.Where(t => t.Missed == 0))      // draw the results
            {
                var live = t.LiveCount >= 5 ? (t.LiveSum / t.LiveCount >= cam.LiveThreshold ? "REAL" : "FAKE")  // enough checks done
                        : t.Box.Width < cam.MinFaceWidth ? "TOO FAR" : "checking";
                var color = t.Name != "Unknown" && live == "REAL" ? Scalar.LimeGreen : Scalar.Red;          // both must pass
                Cv2.Rectangle(frame, t.Box, color, 2);               // bounding box
                var score = t.LiveCount > 0 ? t.LiveSum / t.LiveCount : 0;   // average real score, 0 to 1
                Cv2.PutText(frame, $"{t.Name} {live} {score:F2} w={t.Box.Width} {t.Status}",   // verdict, score, face width
                            new Point(t.Box.X, t.Box.Y - 8),                 // just above the box
                            HersheyFonts.HersheySimplex, cam.LiveThreshold, color, 2);     // same style as before
            }

            foreach (var r in rules)                                      // draw every configured door line
                Cv2.Line(frame, new Point((int)(r.A.X * frame.Width), (int)(r.A.Y * frame.Height)),
                                new Point((int)(r.B.X * frame.Width), (int)(r.B.Y * frame.Height)), Scalar.Yellow, 1);
            Cv2.ImShow("Attendance", frame);            // live window
            if (Cv2.WaitKey(1) == 27) stop.Cancel();            // press Esc to close
            if (Cv2.GetWindowProperty("Attendance", WindowPropertyFlags.Visible) < 1) stop.Cancel(); // X clicked: stop the loop
        }
        Cv2.DestroyWindow(cam.Name);                        // close the window
    }
}