using System.Text.Json;
using CrippledToe.Core.Storage;
using CrippledToe.News.Takes;
using Npgsql;
using NpgsqlTypes;

namespace CrippledToe.News.Archive;

/// <summary>
/// News in Postgres: <c>news_articles</c> (every article seen, kept for <see cref="KeepArticlesFor"/>),
/// <c>coin_news</c> (each coin's latest read) and <c>coin_takes</c> (every take made, to judge them later).
/// </summary>
internal sealed class PostgresNewsArchive(Database database, TimeProvider clock) : INewsArchive
{
    public static readonly TimeSpan KeepArticlesFor = TimeSpan.FromDays(365);
    private static readonly TimeSpan PruneEvery = TimeSpan.FromDays(1);

    private readonly NpgsqlDataSource _db = database.DataSource
        ?? throw new InvalidOperationException("The news archive needs the database to be started.");
    private DateTimeOffset _prunedAt = DateTimeOffset.MinValue;

    public sealed class Schema : IDatabaseSchema
    {
        public string CreateTablesSql => """
            CREATE TABLE IF NOT EXISTS news_articles (
                url text PRIMARY KEY,
                title text NOT NULL,
                source text NOT NULL,
                published_at timestamptz NOT NULL,
                summary text,
                coins text[] NOT NULL,
                found_via text[] NOT NULL,
                first_seen timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS news_articles_published_at ON news_articles (published_at);

            CREATE TABLE IF NOT EXISTS coin_news (
                symbol text PRIMARY KEY,
                fetched_at timestamptz NOT NULL,
                article_urls text[] NOT NULL,
                take_state text NOT NULL,
                take_error text,
                take jsonb,
                take_article_urls text[]
            );

            CREATE TABLE IF NOT EXISTS coin_takes (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                symbol text NOT NULL,
                made_at timestamptz NOT NULL,
                sentiment text NOT NULL,
                take jsonb NOT NULL,
                article_urls text[] NOT NULL
            );
            CREATE INDEX IF NOT EXISTS coin_takes_symbol_made_at ON coin_takes (symbol, made_at DESC);
            """;
    }

    public async Task SaveAsync(CoinNews news, StoredTake? take, bool newTake, CancellationToken ct = default)
    {
        await using var batch = _db.CreateBatch();
        // In a fixed order, so two coins saved at once can't deadlock on articles they share.
        foreach (var article in news.Articles.OrderBy(a => a.Url.AbsoluteUri, StringComparer.Ordinal))
        {
            batch.BatchCommands.Add(Command(
                """
                INSERT INTO news_articles (url, title, source, published_at, summary, coins, found_via, first_seen)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
                ON CONFLICT (url) DO UPDATE SET title = excluded.title, summary = excluded.summary,
                    coins = news_articles.coins || ARRAY(SELECT c FROM unnest(excluded.coins) c WHERE c <> ALL (news_articles.coins)),
                    found_via = news_articles.found_via || ARRAY(SELECT f FROM unnest(excluded.found_via) f WHERE f <> ALL (news_articles.found_via))
                """,
                Text(article.Url.AbsoluteUri), Text(article.Title), Text(article.Source), Time(article.PublishedAt),
                Text(article.Summary), Texts(article.Coins), Texts(article.FoundVia), Time(news.FetchedAt)));
        }

        batch.BatchCommands.Add(Command(
            """
            INSERT INTO coin_news (symbol, fetched_at, article_urls, take_state, take_error, take, take_article_urls)
            VALUES ($1, $2, $3, $4, $5, $6, $7)
            ON CONFLICT (symbol) DO UPDATE SET fetched_at = excluded.fetched_at, article_urls = excluded.article_urls,
                take_state = excluded.take_state, take_error = excluded.take_error, take = excluded.take,
                take_article_urls = excluded.take_article_urls
            """,
            Text(news.Symbol), Time(news.FetchedAt), Texts(Urls(news.Articles.Select(a => a.Url))), Text(news.Take.State.ToString()),
            Text(news.Take.Error), Json(take?.Take), Texts(take is null ? null : Urls(take.MadeFrom))));

        if (newTake && take is not null)
        {
            batch.BatchCommands.Add(Command(
                "INSERT INTO coin_takes (symbol, made_at, sentiment, take, article_urls) VALUES ($1, $2, $3, $4, $5)",
                Text(news.Symbol), Time(take.Take.MadeAt), Text(take.Take.Sentiment.ToString()), Json(take.Take), Texts(Urls(take.MadeFrom))));
        }

        var now = clock.GetUtcNow();
        var isPruning = now - _prunedAt > PruneEvery;
        if (isPruning)
        {
            batch.BatchCommands.Add(Command("DELETE FROM news_articles WHERE published_at < $1", Time(now - KeepArticlesFor)));
        }
        await batch.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        if (isPruning) _prunedAt = now;
    }

    public async Task<SavedNews?> LatestAsync(Coin coin, CancellationToken ct = default)
    {
        await using var command = _db.CreateCommand(
            "SELECT fetched_at, article_urls, take_state, take_error, take, take_article_urls FROM coin_news WHERE symbol = $1");
        command.Parameters.Add(Text(coin.Symbol));
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false)) return null;

        var fetchedAt = reader.GetFieldValue<DateTimeOffset>(0);
        var urls = reader.GetFieldValue<string[]>(1);
        var state = Enum.Parse<TakeState>(reader.GetString(2));
        var error = reader.IsDBNull(3) ? null : reader.GetString(3);
        var take = reader.IsDBNull(4) ? null : JsonSerializer.Deserialize<CoinTake>(reader.GetString(4), StoredJson.Options);
        var takeUrls = reader.IsDBNull(5) ? [] : reader.GetFieldValue<string[]>(5);
        await reader.CloseAsync().ConfigureAwait(false);

        var articles = await ArticlesAsync(urls, ct).ConfigureAwait(false);
        var stored = take is null ? null : new StoredTake(take, [.. takeUrls.Select(u => new Uri(u))]);
        // The take keeps its own numbering; the news shows it numbered for the articles listed.
        return new SavedNews(new CoinNews(coin.Symbol, coin.Name, fetchedAt, articles, new TakeResult(state, stored?.RenumberedFor(articles), error)), stored);
    }

    /// <summary>The articles with these links, in the order given.</summary>
    private async Task<IReadOnlyList<NewsArticle>> ArticlesAsync(string[] urls, CancellationToken ct)
    {
        await using var command = _db.CreateCommand(
            "SELECT url, title, source, published_at, summary, coins, found_via FROM news_articles WHERE url = ANY($1)");
        command.Parameters.Add(Texts(urls));
        var byUrl = new Dictionary<string, NewsArticle>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byUrl[reader.GetString(0)] = new NewsArticle
            {
                Url = new Uri(reader.GetString(0)),
                Title = reader.GetString(1),
                Source = reader.GetString(2),
                PublishedAt = reader.GetFieldValue<DateTimeOffset>(3),
                Summary = reader.IsDBNull(4) ? null : reader.GetString(4),
                Coins = reader.GetFieldValue<string[]>(5),
                FoundVia = reader.GetFieldValue<string[]>(6),
            };
        }
        return [.. urls.Select(u => byUrl.GetValueOrDefault(u)).OfType<NewsArticle>()];
    }

    private static NpgsqlBatchCommand Command(string sql, params NpgsqlParameter[] parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        command.Parameters.AddRange(parameters);
        return command;
    }

    private static string[] Urls(IEnumerable<Uri> urls) => [.. urls.Select(u => u.AbsoluteUri)];

    private static NpgsqlParameter Text(string? value) => new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text };

    private static NpgsqlParameter Texts(IReadOnlyList<string>? values) =>
        new() { Value = (object?)values?.ToArray() ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text };

    private static NpgsqlParameter<DateTimeOffset> Time(DateTimeOffset value) => new() { TypedValue = value.ToUniversalTime() };

    private static NpgsqlParameter Json(CoinTake? take) => new()
    {
        Value = take is null ? DBNull.Value : JsonSerializer.Serialize(take, StoredJson.Options),
        NpgsqlDbType = NpgsqlDbType.Jsonb,
    };
}
