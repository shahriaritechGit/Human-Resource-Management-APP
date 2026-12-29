using InternalCommunicationApp.Models.HR.Attendance;   // result model
using OpenCvSharp;                                     // OpenCV types

namespace InternalCommunicationApp.Helpers.HR.Attendance;

public sealed class FaceMatchHelper : IDisposable      // load once and reuse to save RAM
{
    private const double Threshold = 0.363;            // starting value; tune with your own staff
    private readonly FaceDetectorYN _detector;         // finds faces (YuNet)
    private readonly FaceRecognizerSF _recognizer;     // describes faces (SFace)
    private readonly object _lock = new();             // the models are shared, so one request at a time

    public FaceMatchHelper(string modelFolder)         // folder holding the .onnx files
    {
        _detector = FaceDetectorYN.Create(             // load the detector
            Path.Combine(modelFolder, "face_detection_yunet_2026may.onnx"),
            "", new Size(320, 320), 0.9f, 0.3f, 5000);   // size, min confidence, overlap limit, max candidates
        _recognizer = FaceRecognizerSF.Create(         // load the recognizer
            Path.Combine(modelFolder, "face_recognition_sface_2021dec.onnx"), "");
    }

    public FaceMatchModel Compare(byte[] official, byte[] live) // two image files as bytes
    {
        lock (_lock)                                   // protect the shared models
        {
            using var a = Embed(official);             // numbers for the official photo
            using var b = Embed(live);                 // numbers for the live frame
            if (a is null || b is null)                // a face was missing, or there were several
                return new(false, 0, "Each image must contain exactly one clear face.");

            var score = a.Dot(b) / (Cv2.Norm(a) * Cv2.Norm(b));   // cosine similarity
            var ok = score >= Threshold;                          // accept or reject
            return new(ok, score, ok ? "Matched" : "Not matched");
        }
    }

    public Mat? Embed(byte[] bytes)                   // image bytes -> face embedding
    {
        using var img = Cv2.ImDecode(bytes, ImreadModes.Color);  // decode JPG/PNG
        if (img.Empty()) return null;                            // not a readable image

        var scale = Math.Min(1.0, 640.0 / Math.Max(img.Width, img.Height)); // never enlarge
        if (scale < 1) Cv2.Resize(img, img, new Size(), scale, scale);      // shrink large photos

        _detector.SetInputSize(img.Size());            // tell the detector the image size
        using var faces = new Mat();                   // one row per detected face
        _detector.Detect(img, faces);                  // find faces
        Console.WriteLine($"{img.Width}x{img.Height}: {faces.Rows} face(s)");
        if (faces.Rows != 1) return null;              // require exactly one person

        using var row = faces.Row(0);                  // that face's box and landmarks
        using var aligned = new Mat();                 // straightened face crop
        _recognizer.AlignCrop(img, row, aligned);      // align using the landmarks
        using var feature = new Mat();                 // raw model output
        _recognizer.Feature(aligned, feature);         // compute the embedding
        return feature.Clone();                        // copy, or the next call overwrites it
    }

    public List<Rect> DetectBoxes(Mat frame)                // positions of all faces in a frame
    {
        lock (_lock)                                        // the detector is shared
        {
            _detector.SetInputSize(frame.Size());           // match the frame size
            using var faces = new Mat();                    // one row per face
            _detector.Detect(frame, faces);                 // detect all faces
            var boxes = new List<Rect>(faces.Rows);         // result list
            for (var r = 0; r < faces.Rows; r++)            // read x, y, width, height
            {            
                boxes.Add(new Rect((int)faces.At<float>(r, 0), (int)faces.At<float>(r, 1),
                                   (int)faces.At<float>(r, 2), (int)faces.At<float>(r, 3)));
                
            }
            return boxes;
        }
    }

    public string Identify(Mat frame, Rect box, IReadOnlyDictionary<string, Mat> people) // who is in this box?
    {
        lock (_lock)                                             // models are shared
        {
            _detector.SetInputSize(frame.Size());                // match the frame size
            using var faces = new Mat();                         // detected faces
            _detector.Detect(frame, faces);                      // find faces and landmarks
            for (var r = 0; r < faces.Rows; r++)                 // find the face belonging to this box
            {
                var centre = new Point((int)(faces.At<float>(r, 0) + faces.At<float>(r, 2) / 2),
                                       (int)(faces.At<float>(r, 1) + faces.At<float>(r, 3) / 2));
                if (!box.Contains(centre) || !FaceQualityHelper.IsUsable(faces, r)) continue; // wrong or poor face

                using var row = faces.Row(r);                    // this face's data
                using var aligned = new Mat();                   // straightened crop
                _recognizer.AlignCrop(frame, row, aligned);      // align the face
                using var feature = new Mat();                   // its embedding
                _recognizer.Feature(aligned, feature);           // compute it

                string name = "Unknown";                         // default answer
                double best = 0, second = 0;                     // two highest scores
                foreach (var (person, known) in people)          // compare with everyone
                {
                    var score = feature.Dot(known) / (Cv2.Norm(feature) * Cv2.Norm(known));
                    if (score > best) { second = best; best = score; name = person; } // new leader
                    else if (score > second) second = score;     // new runner-up
                }
                return best >= Threshold && best - second >= 0.05 ? name : "Unknown"; // reject close calls
            }
            return "Unknown";                                    // no usable face
        }
    }
    public void Dispose()                              // free native memory
    {
        _detector.Dispose();
        _recognizer.Dispose();
    }
}