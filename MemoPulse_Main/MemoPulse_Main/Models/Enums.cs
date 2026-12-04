namespace MemoPulse.Models;

public enum TriggerType { Time, Place }
public enum Direction { Arrive, Leave }
public enum Priority { Low, Normal, High }
public enum ReminderStatus { Armed, Paused, Done }
public enum ReminderSource { Manual, Auto }
public enum AlertReason { Location, Time }
public enum AlertState { New, Completed, Snoozed, Dismissed }
