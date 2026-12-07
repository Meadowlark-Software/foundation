/**
 * One scheduled job of a service process, as the API's `MapJobBoard` answers it: what it did last, for an
 * operator's status page. Times are ISO 8601 text; how long the last pass took is in milliseconds.
 */
export interface JobOnBoard {
    readonly name: string;
    readonly description: string;
    readonly enabled: boolean;
    /** Another process of the service holds the job; this one stands by. */
    readonly heldElsewhere: boolean;
    /** This process stands by because its job lock failed, such as during a database outage. */
    readonly lockUnreachable: boolean;
    readonly running: boolean;
    readonly lastStarted: string | null;
    readonly lastTookMilliseconds: number | null;
    readonly lastSucceeded: boolean | null;
    readonly lastSummary: string | null;
    readonly lastFailed: string | null;
    /** The last failure's exception type and message. */
    readonly lastError: string | null;
    readonly passes: number;
    readonly failures: number;
}
