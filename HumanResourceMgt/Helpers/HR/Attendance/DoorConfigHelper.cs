using HumanResourceMgt.Models.HR.Attendance;
using OpenCvSharp;                                      // Point2f
using System.Text.Json;                                 // reads JSON
namespace HumanResourceMgt.Helpers.HR.Attendance;

public static class DoorConfigHelper
{
    private static readonly JsonSerializerOptions Options = new()          // created once
    { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip }; // allow comments

    public static DoorRuleModel[] Load(string path, string camera) =>       // rules for one camera
        JsonSerializer.Deserialize<List<DoorConfigModel>>(File.ReadAllText(path), Options)!
            .Where(d => d.Camera == camera)                                // only this camera's doors
            .SelectMany(d => d.Windows.Select(w => new DoorRuleModel(      // one rule per window
                new Point2f(d.A[0], d.A[1]), new Point2f(d.B[0], d.B[1]),  // the door line
                w.ToPositive, w.From, w.To, $"{w.Action} {d.Name}")))      // result includes door name
            .ToArray();
}