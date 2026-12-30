namespace HumanResourceMgt.Models.HR.Attendance;

public record DoorWindowModel(TimeOnly From, TimeOnly To, bool ToPositive, string Action);    // one time window
public record DoorConfigModel(string Name, string Camera, float[] A, float[] B, List<DoorWindowModel> Windows); // one door