; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-----------------------------------------------------------
ACT001  | Actors   | Error    | ActorGenerator, a case of the protocol has no handler
ACT002  | Actors   | Error    | ActorGenerator, a handler takes a type that is not a case
ACT003  | Actors   | Error    | ActorGenerator, the class cannot have its Receive generated
ACT004  | Actors   | Error    | ActorGenerator, a handler's signature is wrong or repeated
ACT005  | Actors   | Error    | ActorGenerator, a wire protocol holds what cannot cross
ACT006  | Actors   | Error    | ActorGenerator, an actor's state holds what cannot be saved
ACT007  | Actors   | Error    | UnsafeTellAnalyzer, an actor that keeps its state tells another by the short form
ACT008  | Actors   | Error    | UnsavedAnalyzer, an actor that keeps its state can change something that is not saved
ACT009  | Actors   | Error    | SharedWithWorkAnalyzer, work beside an actor uses what its handlers may be changing
ACT010  | Actors   | Error    | ActorGenerator, what was saved or sent before could not be read
ACT011  | Actors   | Error    | ActorGenerator, the recorded shapes are not up to date
ACT012  | Actors   | Error    | WaitingAnalyzer, an actor waits for another
ACT013  | Actors   | Error    | OverwrittenAnalyzer, a change to an actor's state is overwritten
ACT014  | Actors   | Error    | QuestionAnalyzer, the handler of a question does more than read
ACT015  | Actors   | Error    | WaitingAnalyzer, an actor that keeps its state asks another to change
ACT016  | Actors   | Error    | LostReplyAnalyzer, nothing handles the reply to a request an actor sends
ACT017  | Actors   | Error    | LostWorkAnalyzer, a crash loses work that an actor's state waits for
ACT018  | Actors   | Error    | ActorGenerator, ProjectionAnalyzer, an actor cannot be given events, or does what a projection must not
ACT019  | Actors   | Error    | ActorGenerator, PublisherAnalyzer, an actor publishes events that are not its own
ACT020  | Actors   | Error    | ActorGenerator, a projection works out its state in another way than before
ACT021  | Actors   | Error    | LaggingAnalyzer, an actor that keeps its state goes by an answer that may be old
ACT022  | Actors   | Error    | SharedWithWorkAnalyzer, an actor starts something that nobody waits for
ACT023  | Actors   | Error    | IgnoredOutcomeAnalyzer, what became of a message or a wait is ignored
