# 25. Discussion Forum (.NET + React)

ASP.NET Core minimal API and React TypeScript twin of the Reddit-lite forum in [elirc/newcodex3-25-discussion-forum](https://github.com/elirc/newcodex3-25-discussion-forum): communities, posts, threaded comments with a materialized path, votes, hot/top/new sorting, karma, and rate limits.

## What is actually inside

- **One server file.** [server/Program.cs](server/Program.cs) (106 lines): seven endpoints, scoring helpers, an in-memory sliding-window rate limiter, and the record types. Data lives in memory: two fixed communities, two posts, two comments.
- **No packages.** [DiscussionForum.Api.csproj](server/DiscussionForum.Api.csproj) targets `net8.0` with only the Web SDK; there is no database and no Redis. The rate limiter is a per-process `ConcurrentDictionary` of timestamp queues.
- **Votes** are one dictionary keyed by `user:kind:target` with values clamped to -1, 0, or 1, so a vote of 0 acts as an unvote. Scores and karma are recomputed from votes on every read.
- **Comments** use a materialized path built from 4-digit sibling counters (`0001.0002`).
- **The React client is a static mock** of three posts that sorts locally; its "hot" sort (score per minute) is not the server's formula. It never calls the API.

## Running it

Not run for this guide. With the .NET 8 SDK, `dotnet run --project server` should start the API. The client is a standalone Vite package whose `tsconfig.json` extends `../../../tsconfig.base.json` from the parent monorepo [elirc/newcodex3](https://github.com/elirc/newcodex3).

## Production direction (not implemented here)

- Comments stored with `parent_id` plus a materialized path; a unique `(user_id, target_type, target_id)` vote index.
- Cached scores recomputed from canonical votes; Redis-backed limits shared by every API node.

[docs/upskill.md](docs/upskill.md) walks every endpoint with line references, lists verified defects (including a vote-kind loophole that lets one user vote many times on the same post), compares this twin with the TypeScript one, and gives exercises with Checks that run without `dotnet`.
