using OpenCvSharp;                                      // Mat, Rect
using OpenCvSharp.Dnn;                                  // runs ONNX models
namespace HumanResourceMgt.Helpers.HR.Attendance;

public sealed class LivenessHelper : IDisposable        // load once and reuse
{
    private readonly Net _net;                          // MiniFASNet model
    private readonly object _lock = new();              // one camera uses the model at a time
    public LivenessHelper(string modelFolder) =>        // load from AiModels
    _net = Cv2.Dnn.ReadNetFromONNX(Path.Combine(modelFolder, "2.7_80x80_MiniFASNetV2.onnx"))!;   // OpenCvSharp5 name

    
    public double RealScore(Mat frame, Rect face)       // 0 = fake, 1 = real; call before drawing
    {
        lock (_lock)
        {
            var scale = Math.Min(2.7, Math.Min((frame.Width - 1.0) / face.Width,
                                               (frame.Height - 1.0) / face.Height)); // include surroundings
            int w = (int)(face.Width * scale), h = (int)(face.Height * scale);       // crop size
            var x = Math.Clamp(face.X + face.Width / 2 - w / 2, 0, frame.Width - w);    // keep inside picture
            var y = Math.Clamp(face.Y + face.Height / 2 - h / 2, 0, frame.Height - h);

            using var crop = new Mat(frame, new Rect(x, y, w, h));   // view of the frame, no pixel copy
            using var blob = Cv2.Dnn.BlobFromImage(crop, 1.0, new Size(80, 80), new Scalar(), false, false); // model input
            _net.SetInput(blob);                                     // give it to the model
            using var output = _net.Forward();                       // three raw scores

            double a = Math.Exp(output.At<float>(0, 0));             // fake type 1
            double real = Math.Exp(output.At<float>(0, 1));          // real face
            double b = Math.Exp(output.At<float>(0, 2));             // fake type 2
            Console.WriteLine($"face {face.Width}px, scale {scale:F2}, real {real / (a + real + b):F2}");
            return real / (a + real + b);                            // probability of real
        }
    }

    public void Dispose() => _net.Dispose();             // free memory
}