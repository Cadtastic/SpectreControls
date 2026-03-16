#!/usr/bin/env python3
"""
Query the Spectre.Console knowledge vector database.

Usage:
    python query_vectordb.py "How do I nest progress bars inside live display?"
    python query_vectordb.py --category patterns "thread safety"
    python query_vectordb.py --top-k 10 "IRenderable interface"
"""

import argparse
import json
import sys
from pathlib import Path

# Ensure UTF-8 output on Windows
if sys.stdout.encoding != 'utf-8':
    sys.stdout.reconfigure(encoding='utf-8')

import chromadb
from chromadb.config import Settings


def query_database(
    query: str,
    db_dir: str,
    top_k: int = 5,
    category: str | None = None,
    include_metadata: bool = True,
) -> list[dict]:
    """Query the vector database and return relevant chunks.

    Args:
        query: Natural language query
        db_dir: Path to ChromaDB storage
        top_k: Number of results to return
        category: Optional category filter (docs, architecture, patterns)
        include_metadata: Whether to include metadata in results

    Returns:
        List of result dicts with 'text', 'metadata', 'distance'
    """
    db_path = Path(db_dir).resolve()

    if not db_path.exists():
        raise FileNotFoundError(
            f"Database not found at {db_path}. Run build_vectordb.py first."
        )

    client = chromadb.PersistentClient(
        path=str(db_path),
        settings=Settings(anonymized_telemetry=False),
    )

    collection = client.get_collection(name="spectre_console")

    # Build where filter
    where_filter = None
    if category:
        where_filter = {"category": category}

    # Query
    results = collection.query(
        query_texts=[query],
        n_results=top_k,
        where=where_filter,
        include=["documents", "metadatas", "distances"],
    )

    # Format results
    formatted = []
    if results['documents'] and results['documents'][0]:
        for i, doc in enumerate(results['documents'][0]):
            result = {
                'text': doc,
                'distance': results['distances'][0][i] if results['distances'] else None,
                'relevance': 1.0 - (results['distances'][0][i] if results['distances'] else 0),
            }
            if include_metadata and results['metadatas']:
                result['metadata'] = results['metadatas'][0][i]
            formatted.append(result)

    return formatted


def format_results_for_display(results: list[dict]) -> str:
    """Format results for human-readable display."""
    if not results:
        return "No results found."

    output = []
    for i, r in enumerate(results, 1):
        relevance = r.get('relevance', 0)
        meta = r.get('metadata', {})
        source = meta.get('source', 'unknown')
        section = meta.get('subsection', meta.get('section', ''))
        category = meta.get('category', '')

        output.append(f"{'='*80}")
        output.append(f"Result {i} | Relevance: {relevance:.3f} | [{category}] {source}")
        output.append(f"Section: {section}")
        output.append(f"{'='*80}")
        output.append(r['text'])
        output.append("")

    return '\n'.join(output)


def format_results_for_llm(results: list[dict]) -> str:
    """Format results optimized for LLM consumption (Claude Skill)."""
    if not results:
        return "No relevant knowledge found in the Spectre.Console database."

    output = []
    output.append("<spectre_console_knowledge>")

    for i, r in enumerate(results, 1):
        relevance = r.get('relevance', 0)
        meta = r.get('metadata', {})
        source = meta.get('source', 'unknown')
        category = meta.get('category', '')

        output.append(f"<chunk relevance=\"{relevance:.3f}\" source=\"{source}\" category=\"{category}\">")
        output.append(r['text'])
        output.append("</chunk>")

    output.append("</spectre_console_knowledge>")
    return '\n'.join(output)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Query Spectre.Console knowledge base')
    parser.add_argument('query', help='Natural language query')
    parser.add_argument('--db-dir', default=str(Path(__file__).parent / 'chroma_data'),
                        help='Path to ChromaDB storage')
    parser.add_argument('--top-k', type=int, default=5, help='Number of results')
    parser.add_argument('--category', choices=['docs', 'architecture', 'patterns'],
                        help='Filter by category')
    parser.add_argument('--format', choices=['display', 'llm', 'json'], default='display',
                        help='Output format')
    args = parser.parse_args()

    try:
        results = query_database(
            query=args.query,
            db_dir=args.db_dir,
            top_k=args.top_k,
            category=args.category,
        )

        if args.format == 'json':
            print(json.dumps(results, indent=2))
        elif args.format == 'llm':
            print(format_results_for_llm(results))
        else:
            print(format_results_for_display(results))

    except FileNotFoundError as e:
        print(f"Error: {e}", file=sys.stderr)
        sys.exit(1)
