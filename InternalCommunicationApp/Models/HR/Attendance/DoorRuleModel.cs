using OpenCvSharp;                                  // Point2f type
namespace InternalCommunicationApp.Models.HR.Attendance;

// line ends A and B (0 to 1 of the frame), crossing direction, time window, result
public record DoorRuleModel(Point2f A, Point2f B, bool ToPositive, TimeOnly From, TimeOnly To, string Action);