namespace LearnAble.BE.Services.Exceptions;

public sealed class DocumentParserUnavailableException() : Exception("DOC parser is unavailable. Install antiword on the API server or use the supplied Docker image.");
