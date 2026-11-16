namespace LearnAble.BE.API.Models.RequestModel;

public sealed record MonitoringHeartbeatRequestModel(Guid ClientSessionId, long SequenceNumber, string CameraStatus);
