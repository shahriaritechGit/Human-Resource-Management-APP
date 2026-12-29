using InternalCommunicationApp.Models.HR.Attendance;    
using OpenCvSharp;                                      
namespace InternalCommunicationApp.Helpers.HR.Attendance;

public sealed class FaceTrackHelper                     
{
    private readonly List<FaceTrackModel> _tracks = new();  
    private int _nextId = 1;                               

    public IReadOnlyList<FaceTrackModel> Update(List<Rect> boxes) 
    {
        foreach (var track in _tracks)                  
        {
            var best = -1;                              
            var bestScore = 0.3;                        
            for (var i = 0; i < boxes.Count; i++)       
            {
                var score = Overlap(track.Box, boxes[i]);                  
                if (score > bestScore) { best = i; bestScore = score; }    
            }
            if (best < 0) { track.Missed++; continue; } 
            track.Box = boxes[best];                   
            track.Missed = 0;                           
            boxes.RemoveAt(best);                       
        }
        _tracks.RemoveAll(t => t.Missed > 10);          
        foreach (var box in boxes)                      
            _tracks.Add(new FaceTrackModel { Id = _nextId++, Box = box });
        return _tracks;                                 
    }

    private static double Overlap(Rect a, Rect b)       
    {
        var i = a & b;                                  
        double shared = i.Width * i.Height;             
        return shared / (a.Width * a.Height + b.Width * b.Height - shared);
    }
}