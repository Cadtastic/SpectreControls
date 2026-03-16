#!/usr/bin/env python3
"""
Build the Spectre.Console knowledge vector database from local markdown files.

Usage:
    python build_vectordb.py [--knowledge-dir ../knowledge] [--db-dir ./chroma_data]
"""

import argparse
import hashlib
import json
import os
import re
import sys
from datetime import datetime, timezone
from pathlib import Path

import chromadb
from chromadb.config import Settings


# ---------------------------------------------------------------------------
# Chunking helpers
# ---------------------------------------------------------------------------

def split_markdown_into_chunks(text: str, source: str, max_chunk_size: int = 1500) -> list[dict]:
    """Split a markdown document into semantically meaningful chunks.

    Strategy:
    1. Split on H2 (##) headers first — these are major sections
    2. If a section exceeds max_chunk_size, split on H3 (###)
    3. If still too large, split on double-newlines (paragraphs)
    4. If still too large, split on single newlines
    """
    chunks = []

    # Split on ## headers
    h2_pattern = re.compile(r'^## ', re.MULTILINE)
    h2_sections = h2_pattern.split(text)

    # First element is content before the first ## (title, preamble)
    preamble = h2_sections[0].strip()

    # Extract document title from first H1
    title_match = re.match(r'^#\s+(.+)', preamble)
    doc_title = title_match.group(1) if title_match else source

    if preamble:
        chunks.append({
            'text': preamble,
            'source': source,
            'section': doc_title,
            'subsection': 'overview',
        })

    for i, section_text in enumerate(h2_sections[1:], 1):
        # Extract section title from first line
        lines = section_text.strip().split('\n')
        section_title = lines[0].strip() if lines else f'section_{i}'
        section_body = '\n'.join(lines[1:]).strip() if len(lines) > 1 else ''

        full_section = f'## {section_title}\n{section_body}'

        if len(full_section) <= max_chunk_size:
            chunks.append({
                'text': full_section,
                'source': source,
                'section': doc_title,
                'subsection': section_title,
            })
        else:
            # Split on ### headers
            h3_pattern = re.compile(r'^### ', re.MULTILINE)
            h3_sections = h3_pattern.split(full_section)

            for j, h3_text in enumerate(h3_sections):
                h3_text = h3_text.strip()
                if not h3_text:
                    continue

                if j > 0:
                    h3_text = f'### {h3_text}'

                if len(h3_text) <= max_chunk_size:
                    # Extract subsection title
                    h3_title_match = re.match(r'^###\s+(.+)', h3_text)
                    sub_title = h3_title_match.group(1) if h3_title_match else section_title

                    chunks.append({
                        'text': h3_text,
                        'source': source,
                        'section': doc_title,
                        'subsection': f'{section_title} > {sub_title}',
                    })
                else:
                    # Split on paragraphs
                    paragraphs = re.split(r'\n\n+', h3_text)
                    current_chunk = ''

                    for para in paragraphs:
                        if len(current_chunk) + len(para) + 2 > max_chunk_size and current_chunk:
                            chunks.append({
                                'text': current_chunk.strip(),
                                'source': source,
                                'section': doc_title,
                                'subsection': section_title,
                            })
                            current_chunk = para
                        else:
                            current_chunk += '\n\n' + para if current_chunk else para

                    if current_chunk.strip():
                        chunks.append({
                            'text': current_chunk.strip(),
                            'source': source,
                            'section': doc_title,
                            'subsection': section_title,
                        })

    return chunks


def generate_chunk_id(chunk: dict) -> str:
    """Generate a deterministic ID for a chunk."""
    content = f"{chunk['source']}:{chunk['section']}:{chunk['subsection']}:{chunk['text'][:200]}"
    return hashlib.sha256(content.encode()).hexdigest()[:16]


# ---------------------------------------------------------------------------
# Main build logic
# ---------------------------------------------------------------------------

def build_database(knowledge_dir: str, db_dir: str):
    """Build or rebuild the ChromaDB vector database from knowledge files."""

    knowledge_path = Path(knowledge_dir).resolve()
    db_path = Path(db_dir).resolve()

    if not knowledge_path.exists():
        print(f"Error: Knowledge directory not found: {knowledge_path}")
        sys.exit(1)

    # Initialize ChromaDB with persistent storage
    client = chromadb.PersistentClient(
        path=str(db_path),
        settings=Settings(anonymized_telemetry=False),
    )

    # Create or get collection
    # Using the default embedding function (all-MiniLM-L6-v2)
    collection = client.get_or_create_collection(
        name="spectre_console",
        metadata={
            "description": "Spectre.Console documentation, architecture, and patterns",
            "hnsw:space": "cosine",
        },
    )

    # Collect all markdown files
    md_files = sorted(knowledge_path.rglob("*.md"))
    print(f"Found {len(md_files)} knowledge files")

    all_chunks = []
    for md_file in md_files:
        relative = md_file.relative_to(knowledge_path)
        category = relative.parts[0] if len(relative.parts) > 1 else "general"

        content = md_file.read_text(encoding='utf-8')
        chunks = split_markdown_into_chunks(content, str(relative))

        for chunk in chunks:
            chunk['category'] = category
            chunk['file'] = str(relative)

        all_chunks.extend(chunks)
        print(f"  {relative}: {len(chunks)} chunks")

    print(f"\nTotal chunks: {len(all_chunks)}")

    if not all_chunks:
        print("No chunks to index!")
        return

    # Clear existing data and re-index
    existing = collection.count()
    if existing > 0:
        print(f"Clearing {existing} existing entries...")
        # Get all existing IDs and delete them
        all_existing = collection.get()
        if all_existing['ids']:
            collection.delete(ids=all_existing['ids'])

    # Prepare batch data
    ids = []
    documents = []
    metadatas = []

    for chunk in all_chunks:
        chunk_id = generate_chunk_id(chunk)
        ids.append(chunk_id)
        documents.append(chunk['text'])
        metadatas.append({
            'source': chunk['source'],
            'section': chunk['section'],
            'subsection': chunk['subsection'],
            'category': chunk['category'],
            'file': chunk['file'],
            'indexed_at': datetime.now(timezone.utc).isoformat(),
        })

    # ChromaDB has a batch limit, process in batches of 100
    batch_size = 100
    for i in range(0, len(ids), batch_size):
        batch_end = min(i + batch_size, len(ids))
        collection.add(
            ids=ids[i:batch_end],
            documents=documents[i:batch_end],
            metadatas=metadatas[i:batch_end],
        )
        print(f"  Indexed batch {i // batch_size + 1}/{(len(ids) + batch_size - 1) // batch_size}")

    # Save build metadata
    meta = {
        'built_at': datetime.now(timezone.utc).isoformat(),
        'total_chunks': len(all_chunks),
        'files_processed': len(md_files),
        'categories': list(set(c['category'] for c in all_chunks)),
        'knowledge_dir': str(knowledge_path),
    }

    meta_path = db_path / 'build_metadata.json'
    meta_path.write_text(json.dumps(meta, indent=2), encoding='utf-8')

    print(f"\nDatabase built successfully!")
    print(f"  Location: {db_path}")
    print(f"  Chunks indexed: {len(all_chunks)}")
    print(f"  Categories: {', '.join(meta['categories'])}")


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Build Spectre.Console vector database')
    parser.add_argument('--knowledge-dir', default=str(Path(__file__).parent.parent / 'knowledge'),
                        help='Path to knowledge directory')
    parser.add_argument('--db-dir', default=str(Path(__file__).parent / 'chroma_data'),
                        help='Path to ChromaDB storage directory')
    args = parser.parse_args()

    build_database(args.knowledge_dir, args.db_dir)
