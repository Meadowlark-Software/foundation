/** Represents the status of a scheduled job, as the API's `MapJobBoard` returns it. */
export interface JobOnBoard {
    /** The job's name. */
    readonly name: string;
    /** The job's description. */
    readonly description: string;
    /** Whether the job is enabled. */
    readonly enabled: boolean;
    /** Whether another process holds the job. */
    readonly heldElsewhere: boolean;
    /** Whether the process that sent the board cannot reach the job's lock, such as during a database outage. */
    readonly lockUnreachable: boolean;
    /** Whether a pass is running. */
    readonly running: boolean;
    /** The time the latest pass started, as an ISO 8601 string, or `null` if no pass has started. */
    readonly lastStarted: string | null;
    /** The duration of the latest finished pass, in milliseconds. */
    readonly lastTookMilliseconds: number | null;
    /** Whether the latest finished pass succeeded, or `null` if no pass has finished. */
    readonly lastSucceeded: boolean | null;
    /** The summary of the latest successful pass. */
    readonly lastSummary: string | null;
    /** The time the latest failed pass started, as an ISO 8601 string. */
    readonly lastFailed: string | null;
    /** The exception type and message of the latest failed pass. */
    readonly lastError: string | null;
    /** The number of successful passes since the process started. */
    readonly passes: number;
    /** The number of failed passes since the process started. */
    readonly failures: number;
}
