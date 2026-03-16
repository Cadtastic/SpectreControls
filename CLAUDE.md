# SpectreControls

Custom Spectre.Console controls and knowledge base for building thread-safe, composable console UI components.

## Project Structure

- `knowledge/` — Curated documentation, architecture analysis, and patterns (source for vector DB)
- `vectordb/` — ChromaDB vector database and Python tooling
- `skill/` — Reference material for the spectre-console Claude Skill
- `spectre-console/` — The Claude Skill (SKILL.md)

## Skills

This project includes the `spectre-console` skill for expert Spectre.Console assistance. The skill:
1. Checks if the knowledge base needs refreshing from GitHub
2. Queries a local ChromaDB vector database with 168 indexed chunks
3. Provides thread-safe composition patterns and code examples

## Key Commands

```bash
# Query the knowledge base
cd vectordb && python query_vectordb.py "your question here"

# Check if knowledge base needs updating
cd vectordb && python update_from_github.py --check-only

# Force update from GitHub
cd vectordb && python update_from_github.py --force

# Rebuild vector DB from knowledge files
cd vectordb && python build_vectordb.py
```
