"""Side-by-side LLM test for Crippled Toe news summaries.

Feeds the same 20 articles per coin (articles.json) to each shortlisted model
with the same prompt, and writes every answer plus token use, cost and time to
results/. Models without an API key in the environment are skipped.

Setup (once):
    pip install anthropic google-genai openai
    set the keys you have:  ANTHROPIC_API_KEY, GEMINI_API_KEY, OPENAI_API_KEY
Run:
    python run_test.py                          # all models
    python run_test.py gemini-2.5-flash-lite    # only the models you name
Cost: about 3 coins x ~1.5K tokens in, well under $0.01 per model.
"""
import json
import os
import sys
import pathlib
import time

HERE = pathlib.Path(__file__).parent
OUT = HERE / "results"

# Prices per 1M tokens (input, output), checked 17 Dec 2026.
MODELS = {
    "claude-haiku-5-5": ("ANTHROPIC_API_KEY", 0.10, 0.50),
    "gemini-2.5-flash-lite": ("GEMINI_API_KEY", 0.10, 0.40),
    "gpt-6-luna": ("OPENAI_API_KEY", 0.10, 0.50),
}

PROMPT = """You are the news analyst inside a personal crypto app for a careful beginner.
Below are the {n} most recent news headlines about {coin}, each with source and date.

Do four things:
1. Read all of them.
2. Summarize what is going on with {coin} in 3 to 5 plain sentences a beginner understands.
3. Judge the overall sentiment as exactly one of: positive, mixed, negative. Explain why in one sentence.
4. Flag where sources disagree or contradict each other, naming the sources. If they don't disagree, say so.
Also list headlines that are off-topic (not really about {coin}) so they can be filtered out.
Only use what the headlines say; don't add outside facts.

Answer only with JSON in this shape:
{{"summary": "...", "sentiment": "positive|mixed|negative", "sentiment_reason": "...",
  "disagreements": [{{"topic": "...", "sources": ["..."], "detail": "..."}}],
  "off_topic": ["headline", ...]}}

Headlines:
{articles}"""


def build_prompt(coin, articles):
    lines = "\n".join(
        f"{i}. [{a['published'][:10]}] {a['source']}: {a['title']}"
        for i, a in enumerate(articles, 1)
    )
    return PROMPT.format(n=len(articles), coin=coin, articles=lines)


def call(model, prompt):
    """Returns (text, input_tokens, output_tokens)."""
    if model.startswith("claude"):
        import anthropic

        r = anthropic.Anthropic().messages.create(
            model=model,
            max_tokens=4000,
            output_config={"effort": "low"},
            messages=[{"role": "user", "content": prompt}],
        )
        text = "".join(b.text for b in r.content if b.type == "text")
        return text, r.usage.input_tokens, r.usage.output_tokens
    if model.startswith("gemini"):
        from google import genai

        # Keep the client open for the call: a temporary Client() is closed
        # as soon as it's garbage-collected (google-genai 3.x), which fails
        # with "Cannot send a request, as the client has been closed".
        with genai.Client() as client:
            r = client.models.generate_content(model=model, contents=prompt)
        u = r.usage_metadata
        return r.text, u.prompt_token_count, u.candidates_token_count
    from openai import OpenAI

    r = OpenAI().responses.create(model=model, input=prompt)
    return r.output_text, r.usage.input_tokens, r.usage.output_tokens


def main():
    batch = json.loads((HERE / "articles.json").read_text(encoding="utf-8"))
    OUT.mkdir(exist_ok=True)
    only = sys.argv[1:]
    unknown = [m for m in only if m not in MODELS]
    if unknown:
        sys.exit(f"unknown model(s): {', '.join(unknown)}; choose from {', '.join(MODELS)}")
    summary_file = OUT / "summary.json"
    # Keep earlier rows for models not run this time, so a partial re-run adds to them.
    old_rows = json.loads(summary_file.read_text(encoding="utf-8")) if summary_file.exists() else []
    summary = [r for r in old_rows if only and r["model"] not in only]
    for model, (key, p_in, p_out) in MODELS.items():
        if only and model not in only:
            continue
        if not os.environ.get(key):
            print(f"skip {model}: {key} not set")
            continue
        for coin, articles in batch.items():
            start = time.time()
            try:
                text, tin, tout = call(model, build_prompt(coin, articles))
            except Exception as e:  # keep going with the other models
                print(f"{model} / {coin}: ERROR {e}")
                continue
            secs = time.time() - start
            cost = tin / 1e6 * p_in + tout / 1e6 * p_out
            name = f"{model}__{coin.split()[0].lower()}.json"
            (OUT / name).write_text(text, encoding="utf-8")
            row = dict(model=model, coin=coin, seconds=round(secs, 1),
                       input_tokens=tin, output_tokens=tout, cost_usd=round(cost, 5))
            summary.append(row)
            print(row)
    summary_file.write_text(json.dumps(summary, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
