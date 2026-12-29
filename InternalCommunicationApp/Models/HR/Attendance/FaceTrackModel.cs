using OpenCvSharp;
namespace InternalCommunicationApp.Models.HR.Attendance
{
    public sealed class FaceTrackModel
    {
        public int Id { get; init; }                        
        public Rect Box { get; set; }                       
        public int Missed { get; set; }
        public Point2f? LastPoint { get; set; } // previous face centre, needed to detect a crossing
        public string Name { get; set; } = "Unknown";   // recognised employee
        public string Status { get; set; } = "-";       // last crossing: IN or OUT

        public double LiveSum { get; set; }    // total of liveness scores
        public int LiveCount { get; set; }     // number of checks done
    }
}
