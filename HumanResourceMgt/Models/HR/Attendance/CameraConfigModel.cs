namespace InternalCommunicationApp.Models.HR.Attendance;

// one camera and its own settings
public record CameraConfigModel(string Name, string Source, bool Enabled, int MinFaceWidth, double LiveThreshold);