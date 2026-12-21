namespace BatchPrint.Web.Models;

// Stored as text in the Status / PausedReason columns: the names must match the CHECK constraints.

public enum LabelPrintRunStatus { Created, Running, Paused, Finished, Closed, Cancelled }

/// <summary>Item status. Jobs (LabelPrintJob.Status) use the same values, except Pending.</summary>
public enum LabelPrintItemStatus { Pending, Submitting, Submitted, Completed, Failed, Unknown, NotAcknowledged }

public enum PauseReason { Operator, Auto, Restart }
