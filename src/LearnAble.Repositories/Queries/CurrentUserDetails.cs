using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Queries;

public sealed record CurrentUserDetails(AppUser User, bool GoogleLinked);
