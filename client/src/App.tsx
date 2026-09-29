import { useMemo, useState } from "react";

const seed = [
  { id: "post-1", title: "How do you model votes safely?", community: "dotnet", score: 42, createdMinutesAgo: 480 },
  { id: "post-2", title: "Drag state without losing your mind", community: "react", score: 18, createdMinutesAgo: 120 },
  { id: "post-3", title: "Materialized paths for nested comments", community: "dotnet", score: 9, createdMinutesAgo: 40 }
];

export default function App() {
  const [sort, setSort] = useState<"hot" | "top" | "new">("hot");
  const posts = useMemo(() => [...seed].sort((a, b) => sort === "top" ? b.score - a.score : sort === "new" ? a.createdMinutesAgo - b.createdMinutesAgo : b.score / b.createdMinutesAgo - a.score / a.createdMinutesAgo), [sort]);

  return (
    <main>
      <header>
        <h1>Forum</h1>
        <nav>
          {(["hot", "top", "new"] as const).map((mode) => <button key={mode} className={sort === mode ? "active" : ""} onClick={() => setSort(mode)}>{mode}</button>)}
        </nav>
      </header>

      <section>
        {posts.map((post) => (
          <article key={post.id}>
            <div className="votes">
              <button>Up</button>
              <strong>{post.score}</strong>
              <button>Down</button>
            </div>
            <div>
              <p>r/{post.community}</p>
              <h2>{post.title}</h2>
              <small>Threaded comments use parent id plus materialized path.</small>
            </div>
          </article>
        ))}
      </section>
    </main>
  );
}
