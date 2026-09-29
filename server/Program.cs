using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var communities = new[] { new Community("c-dotnet", "dotnet"), new Community("c-react", "react") };
var posts = new List<Post>
{
    new("post-1", "c-dotnet", "u-ada", "How do you model votes safely?", DateTimeOffset.UtcNow.AddHours(-8)),
    new("post-2", "c-react", "u-grace", "Drag state without losing your mind", DateTimeOffset.UtcNow.AddHours(-2))
};
var comments = new List<Comment>
{
    new("com-1", "post-1", null, "0001", "Unique constraints are the real moderator here.", "u-katherine", DateTimeOffset.UtcNow.AddHours(-6)),
    new("com-2", "post-1", "com-1", "0001.0001", "Then cache the score after writes.", "u-grace", DateTimeOffset.UtcNow.AddHours(-5))
};
var votes = new ConcurrentDictionary<string, Vote>();
var rateLimit = new ConcurrentDictionary<string, Queue<DateTimeOffset>>();

app.MapGet("/api/communities", () => Results.Ok(communities));

app.MapGet("/api/communities/{communityId}/posts", (string communityId, string sort) =>
{
    var query = posts.Where(post => post.CommunityId == communityId)
        .Select(post => new PostView(post, Score(post.Id), HotScore(post)));

    query = sort switch
    {
        "top" => query.OrderByDescending(post => post.Score),
        "new" => query.OrderByDescending(post => post.Post.CreatedAt),
        _ => query.OrderByDescending(post => post.HotScore)
    };

    return Results.Ok(query);
});

app.MapPost("/api/posts", (CreatePostRequest request) =>
{
    if (!Allow($"post:{request.AuthorId}", 3, TimeSpan.FromMinutes(10))) return Results.StatusCode(429);
    var post = new Post($"post-{posts.Count + 1}", request.CommunityId, request.AuthorId, request.Title, DateTimeOffset.UtcNow);
    posts.Add(post);
    return Results.Created($"/api/posts/{post.Id}", post);
});

app.MapGet("/api/posts/{postId}/comments", (string postId) =>
    Results.Ok(comments.Where(comment => comment.PostId == postId).OrderBy(comment => comment.Path)));

app.MapPost("/api/posts/{postId}/comments", (string postId, CreateCommentRequest request) =>
{
    if (!Allow($"comment:{request.AuthorId}", 12, TimeSpan.FromMinutes(10))) return Results.StatusCode(429);
    var siblings = comments.Count(comment => comment.PostId == postId && comment.ParentId == request.ParentId);
    var parentPath = request.ParentId is null ? "" : comments.First(comment => comment.Id == request.ParentId).Path + ".";
    var comment = new Comment($"com-{comments.Count + 1}", postId, request.ParentId, $"{parentPath}{siblings + 1:0000}", request.Body, request.AuthorId, DateTimeOffset.UtcNow);
    comments.Add(comment);
    return Results.Created($"/api/posts/{postId}/comments/{comment.Id}", comment);
});

app.MapPut("/api/votes", (VoteRequest request) =>
{
    var key = $"{request.UserId}:{request.TargetKind}:{request.TargetId}";
    votes[key] = new Vote(request.UserId, request.TargetKind, request.TargetId, Math.Clamp(request.Value, -1, 1));
    return Results.Ok(new { targetId = request.TargetId, score = Score(request.TargetId) });
});

app.MapGet("/api/users/{userId}/karma", (string userId) =>
{
    var authoredPostIds = posts.Where(post => post.AuthorId == userId).Select(post => post.Id);
    var authoredCommentIds = comments.Where(comment => comment.AuthorId == userId).Select(comment => comment.Id);
    return Results.Ok(new { userId, karma = authoredPostIds.Concat(authoredCommentIds).Sum(Score) });
});

app.Run();

int Score(string targetId) => votes.Values.Where(vote => vote.TargetId == targetId).Sum(vote => vote.Value);

double HotScore(Post post)
{
    var score = Math.Max(Math.Abs(Score(post.Id)), 1);
    var sign = Math.Sign(Score(post.Id));
    var seconds = (post.CreatedAt - new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds;
    return Math.Log10(score) * sign + seconds / 45000;
}

bool Allow(string key, int max, TimeSpan window)
{
    var now = DateTimeOffset.UtcNow;
    var queue = rateLimit.GetOrAdd(key, _ => new Queue<DateTimeOffset>());
    lock (queue)
    {
        while (queue.Count > 0 && now - queue.Peek() > window) queue.Dequeue();
        if (queue.Count >= max) return false;
        queue.Enqueue(now);
        return true;
    }
}

record Community(string Id, string Slug);
record Post(string Id, string CommunityId, string AuthorId, string Title, DateTimeOffset CreatedAt);
record Comment(string Id, string PostId, string? ParentId, string Path, string Body, string AuthorId, DateTimeOffset CreatedAt);
record Vote(string UserId, string TargetKind, string TargetId, int Value);
record PostView(Post Post, int Score, double HotScore);
record CreatePostRequest(string CommunityId, string AuthorId, string Title);
record CreateCommentRequest(string AuthorId, string? ParentId, string Body);
record VoteRequest(string UserId, string TargetKind, string TargetId, int Value);
