# Discussion Forum (.NET) Upskill Notes

This is the ASP.NET Core minimal API + React twin of the TypeScript `25-discussion-forum` ([elirc/newcodex3-25-discussion-forum](https://github.com/elirc/newcodex3-25-discussion-forum)). The whole server is [Program.cs](../server/Program.cs) (106 lines). Read it top to bottom, then use this guide. Nothing was run with `dotnet`; framework-default behaviour is marked **(verify)**.

## What Is Actually Here

- Seed data ([L8-L18](../server/Program.cs#L8-L18)): communities `c-dotnet` and `c-react`; `post-1` (8 hours old) and `post-2` (2 hours old); comments `com-1` (path `0001`) and its reply `com-2` (path `0001.0001`), both on `post-1`.
- `votes` is a `ConcurrentDictionary<string, Vote>` ([L19](../server/Program.cs#L19)); `posts` and `comments` are plain `List<T>`.
- `rateLimit` maps a key to a `Queue<DateTimeOffset>` ([L20](../server/Program.cs#L20)), locked per key in `Allow` ([L86-L97](../server/Program.cs#L86-L97)).
- No authentication: author and voter ids are request-body fields.

## Endpoint Map

| Method + path | Lines | Behavior |
| --- | --- | --- |
| `GET /api/communities` | [L22](../server/Program.cs#L22) | The two seeded communities |
| `GET /api/communities/{communityId}/posts?sort=` | [L24-L37](../server/Program.cs#L24-L37) | Posts with computed score and hot score; `top`, `new`, anything else means hot |
| `POST /api/posts` | [L39-L45](../server/Program.cs#L39-L45) | 3 posts per author per 10 minutes, else 429; community not checked |
| `GET /api/posts/{postId}/comments` | [L47-L48](../server/Program.cs#L47-L48) | Comments ordered by `Path` |
| `POST /api/posts/{postId}/comments` | [L50-L58](../server/Program.cs#L50-L58) | 12 comments per author per 10 minutes; path = parent path + next sibling number |
| `PUT /api/votes` | [L60-L65](../server/Program.cs#L60-L65) | Upsert a vote under `user:kind:target`; value clamped to -1..1 |
| `GET /api/users/{userId}/karma` | [L67-L72](../server/Program.cs#L67-L72) | Sum of scores of the user's posts and comments |

## Trace: Reply, Vote, Read The Feed

1. `POST /api/posts/post-1/comments` with `{ "authorId": "u-ada", "parentId": "com-1", "body": "Agreed" }`. `Allow("comment:u-ada", 12, 10 min)` ([L52](../server/Program.cs#L52)) drops timestamps older than the window, rejects at 12, else records now. [L53](../server/Program.cs#L53) counts existing siblings (same post, same parent): 1 (`com-2`). [L54](../server/Program.cs#L54) finds the parent with `First` (throws if missing) and takes `0001.`. [L55](../server/Program.cs#L55) formats `siblings + 1` as `0000`, giving path `0001.0002` and id `com-3`.
2. `PUT /api/votes` with `{ "userId": "u-grace", "targetKind": "post", "targetId": "post-1", "value": 1 }`. Key `u-grace:post:post-1` ([L62](../server/Program.cs#L62)); the vote is stored with `Math.Clamp(value, -1, 1)` ([L63](../server/Program.cs#L63)); the response includes the target's new score from `Score` ([L76](../server/Program.cs#L76)), a scan of every vote.
3. `GET /api/communities/c-dotnet/posts?sort=hot`. Each post becomes a `PostView` with `Score` and `HotScore` ([L27](../server/Program.cs#L27)). `HotScore` ([L78-L84](../server/Program.cs#L78-L84)) is `log10(max(|score|, 1)) * sign + secondsSince2020 / 45000`. The `sort` parameter is a non-nullable `string`, so a request without `?sort=` is expected to fail binding with 400 rather than default to hot **(verify)**.

## Compared With The TypeScript Twin

| Concern | TypeScript twin | This .NET twin |
| --- | --- | --- |
| Identity | `x-user-id` header with default user | `AuthorId` / `UserId` in the body |
| Storage | Prisma + Postgres | In-memory lists and dictionaries |
| Community lookup | By slug, 404 if missing | By id; unknown ids just return an empty list; post creation does not check |
| Path segment | 25-character cuid | 4-digit sibling counter |
| Parent check | Must exist on the same post | `First` by id: missing parent throws, a parent on another post is accepted |
| Vote storage | `PostVote` / `CommentVote` with unique constraints | One dictionary keyed by `user:kind:target` |
| Vote values | `UP` / `DOWN`, no unvote | Integers clamped to -1..1; 0 is an unvote |
| Score | Stored and updated per vote (post path has a lost-update bug) | Recomputed from all votes on each read |
| Karma | Stored counter | Computed on read |
| Hot formula | Epoch 2005-12-08T08:00Z, rounded to 7 decimals, stored | Epoch 2020-01-01, unrounded, computed per request |
| Rate limit | Redis fixed window, 5 posts / 60 s, 409, shared | In-process sliding log, 3 posts and 12 comments / 10 min, 429, per instance |

## Findings Worth Discussing

1. **One user can vote many times on the same target.** The dictionary key includes the client-supplied `TargetKind` ([L62](../server/Program.cs#L62)), but `Score` sums by `TargetId` only ([L76](../server/Program.cs#L76)). Voting on `post-1` as `post`, `comment`, and `anything` stores three votes that all count. Verified with a JavaScript port (Exercise 3). Fix: validate `TargetKind` against a fixed set and verify the target exists and has that kind, or key by target alone.
2. **The 4-digit path counter breaks ordering at 10,000 siblings.** `{n:0000}` pads to at least four digits, so the 10,000th sibling gets `10000`, which sorts between `1000` and `1001` (verified). Sibling counts are also computed with `Count` at insert time ([L53](../server/Program.cs#L53)), so two concurrent replies can get the same path.
3. **Missing or foreign parents.** `First` at [L54](../server/Program.cs#L54) throws `InvalidOperationException` for an unknown `ParentId` (a 500), and it does not filter by `postId`, so a reply can inherit the path of a comment on a different post. The TS twin checks both.
4. **No existence checks on posts, comments, or votes.** Posts can target any `CommunityId` ([L42](../server/Program.cs#L42)), comments any `postId`, and votes any `TargetId`.
5. **Self-voting and identity by parameter.** `UserId` is trusted, so anyone can vote as anyone and authors can vote for themselves; karma ([L67-L72](../server/Program.cs#L67-L72)) includes those votes.
6. **Scores scan all votes.** `Score` is O(total votes), and `HotScore` calls it twice ([L80-L81](../server/Program.cs#L80-L81)); the feed calls `Score` once more per post ([L27](../server/Program.cs#L27)). Fine for a demo, the reason real systems store counters (and then have to handle concurrency, as the TS twin's Finding 1 shows).
7. **Rate limits are per process and never shrink.** The sliding log in `Allow` is correct and locked per key, but each API instance has its own counts, and keys are never removed from `rateLimit`, so memory grows with the number of distinct authors.
8. **Unsafe lists.** `posts` and `comments` are `List<T>` written by concurrent requests ([L43](../server/Program.cs#L43), [L56](../server/Program.cs#L56)) and ids come from `Count + 1`.
9. **Client and server disagree on "hot".** [App.tsx L11](../client/src/App.tsx#L11) sorts by `score / minutesAgo`, which ranks the mock's newest post first (`post-3`, then `post-2`, then `post-1`, verified); the server uses the log-plus-age formula. Neither the labels (`r/` in the client, `c/` in the TS twin) nor the data come from the API.

## Exercises

Each **Check** runs with `grep` or plain Node; no `dotnet` needed.

1. **Count endpoints.** **Check:** `grep -c "app.Map" server/Program.cs` prints `7`.

2. **Find the 429s.** **Check:** `grep -n "StatusCode(429)" server/Program.cs` prints lines 41 and 52. Compare with the TS twin, which returns 409 for the same condition.

3. **Reproduce Finding 1.** Port the vote store:
   ```js
   import test from "node:test";
   import assert from "node:assert/strict";
   const votes = new Map();
   const put = (u, kind, t, v) => votes.set(`${u}:${kind}:${t}`, { t, v: Math.max(-1, Math.min(1, v)) }); // L62-L63
   const score = (t) => [...votes.values()].filter((x) => x.t === t).reduce((s, x) => s + x.v, 0);      // L76
   test("kind loophole", () => {
     put("u1", "post", "post-1", 1); put("u1", "comment", "post-1", 1); put("u1", "anything", "post-1", 5);
     assert.equal(score("post-1"), 3);
   });
   ```
   **Check:** `node --test` reports `# pass 1`. Then change the key to `${u}:${t}` and confirm the score becomes 1.

4. **Reproduce Finding 2.** **Check:** with `fmt = (n) => String(n).padStart(4, "0")`, sorting `[fmt(1), fmt(2), fmt(1000), fmt(1001), fmt(9999), fmt(10000)]` gives `["0001", "0002", "1000", "10000", "1001", "9999"]`.

5. **Port `HotScore`.** Goal: compare it with the TS twin's `hotScore`.
   **Check:** your port with epoch `Date.UTC(2020, 0, 1) / 1000` and the TS version with epoch `1_134_028_800` differ by a constant for any two posts, so `hotA(p1) - hotA(p2) === hotB(p1) - hotB(p2)` within `1e-6`. Explain why the epoch never affects ordering.

6. **Design a vote endpoint without the loophole.** Goal: replace [L60-L65](../server/Program.cs#L60-L65).
   **Check:** your design rejects unknown `TargetKind` values with 400, returns 404 for missing targets, keys votes by `(userId, targetKind, targetId)` only after validating that the target id belongs to that kind, and rejects votes where the voter is the author (or says why it allows them).

7. **Make paths order-safe.** Goal: pick a segment format that never overflows.
   **Check:** your format has a fixed width that covers the maximum sibling count you allow (and you enforce that maximum), or uses a sortable id like the TS twin; and the sibling number is assigned under a lock or by the database.

## Interview Prompts Grounded In This Code

- Compute-on-read (this twin's `Score`) vs stored counters (the TS twin's `score` column): what does each cost, and which bugs can each have?
- Why does an in-process rate limiter ([L86-L97](../server/Program.cs#L86-L97)) stop working when you scale to three instances?
- Why must the server validate `TargetKind`? Use Finding 1.
- What does the sibling-counter path buy you over cuid segments, and what does it cost?

## Verification Notes

Refined on 2026-10-06. Line references were read from source. Findings 1, 2, and 9 and Exercises 3 and 4 were checked by porting the vote store, the path formatter, and the client sort to JavaScript and running them with `node --test` (3 tests passing). Exercise 1 and 2 greps were run. `dotnet` was not run; **(verify)** items describe expected framework behaviour.
