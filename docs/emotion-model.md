# Emotion model
Pure synchronous numerical evaluation over NPC-specific appraisals of accessible memories, personality, previous emotion and situation. Eight independent emotional dimensions and five behavioural inclinations. No LLM or event dispatch. Inclinations are scores, not actions. Appraisal salience is supplied by the caller and can reactivate old memories. Coefficients are provisional gameplay tuning, not clinical psychology.

Fixed-size value types and span input avoid per-evaluation heap allocations on the normal path. Duplicate appraisal checking is quadratic; keep active recall sets small until profiling warrants a different approach. Memory access is checked by the existing model. Appraisal generation, persistent emotional associations, elapsed-time scheduling, NPC behaviour selection and game integration remain future work. No automatic memory-to-appraisal inference is claimed.

Run: dotnet run --project tests/Emotion.Specs
