# 25. Discussion Forum (.NET + React)

ASP.NET Core and React TypeScript clone for a Reddit-lite forum with communities, threaded comments, votes, ranking, karma, and rate limiting.

## What is inside

- Minimal API for communities, posts, nested comments, vote dedupe, hot/top/new sorting, karma, and a Redis-shaped rate limiter.
- React feed showing sort modes, voting, and threaded comment previews.
- Docs covering adjacency lists, materialized paths, ranking algorithms, and Redis rate limits.

## Production architecture

- Store comments with `parent_id` and a materialized path for efficient nested reads.
- Enforce one vote per user per target with a unique database constraint.
- Cache hot feeds but recompute scores from canonical votes.
- Use Redis token buckets for post and comment creation limits.
