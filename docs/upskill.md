# Discussion Forum Upskill Notes

## Core patterns

- Adjacency lists are simple for writes; materialized paths make nested reads and ordering easier.
- Vote deduplication belongs in the database with a unique `(user_id, target_type, target_id)` index.
- Hot ranking combines score and age so new good posts can surface.
- Karma is derived from votes on authored posts/comments.
- Rate limits should live in Redis so every API node shares the same counters.

## Production checklist

- Transactionally update vote rows and cached scores.
- Prevent users from voting more than once on the same target.
- Paginate comments by path and depth.
- Enforce community membership/moderator permissions.
- Tune hot ranking for your product, not just a copied formula.

## Interview prompts

- What are the tradeoffs between adjacency lists and materialized paths?
- How do you keep vote counts correct under retries?
- Why is Redis useful for rate limiting?
- How would you migrate a comment tree model later?
