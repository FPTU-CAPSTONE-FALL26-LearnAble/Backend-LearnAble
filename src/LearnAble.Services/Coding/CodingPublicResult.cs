namespace LearnAble.BE.Services.Coding;

public sealed record CodingPublicResult(string Verdict, string? Stdout, string? Stderr, string? CompilationOutput);
