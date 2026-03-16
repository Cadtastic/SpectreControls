#!/usr/bin/env python3
"""
Simple HTTP API for querying the Spectre.Console vector database.
Can be used by the Claude Skill via subprocess or HTTP.

Usage:
    python serve.py [--port 8901]

    # Or just use as a module:
    from serve import handle_query
"""

import argparse
import json
import sys
from http.server import HTTPServer, BaseHTTPRequestHandler
from pathlib import Path
from urllib.parse import urlparse, parse_qs

# Add parent to path for imports
sys.path.insert(0, str(Path(__file__).parent))
from query_vectordb import query_database, format_results_for_llm


DB_DIR = str(Path(__file__).parent / 'chroma_data')


def handle_query(
    query: str,
    top_k: int = 5,
    category: str | None = None,
    output_format: str = 'llm',
) -> str:
    """Handle a query and return formatted results.

    Args:
        query: Natural language query
        top_k: Number of results
        category: Optional category filter
        output_format: 'llm' for Claude-optimized, 'json' for raw

    Returns:
        Formatted string with results
    """
    results = query_database(
        query=query,
        db_dir=DB_DIR,
        top_k=top_k,
        category=category,
    )

    if output_format == 'json':
        return json.dumps(results, indent=2)
    else:
        return format_results_for_llm(results)


class QueryHandler(BaseHTTPRequestHandler):
    """Simple HTTP handler for vector DB queries."""

    def do_GET(self):
        parsed = urlparse(self.path)

        if parsed.path == '/query':
            params = parse_qs(parsed.query)
            query = params.get('q', [''])[0]
            top_k = int(params.get('top_k', ['5'])[0])
            category = params.get('category', [None])[0]
            fmt = params.get('format', ['llm'])[0]

            if not query:
                self.send_response(400)
                self.send_header('Content-Type', 'application/json')
                self.end_headers()
                self.wfile.write(json.dumps({'error': 'Missing query parameter "q"'}).encode())
                return

            try:
                result = handle_query(query, top_k, category, fmt)
                self.send_response(200)
                content_type = 'application/json' if fmt == 'json' else 'text/plain'
                self.send_header('Content-Type', content_type)
                self.end_headers()
                self.wfile.write(result.encode())
            except Exception as e:
                self.send_response(500)
                self.send_header('Content-Type', 'application/json')
                self.end_headers()
                self.wfile.write(json.dumps({'error': str(e)}).encode())

        elif parsed.path == '/health':
            self.send_response(200)
            self.send_header('Content-Type', 'application/json')
            self.end_headers()
            self.wfile.write(json.dumps({'status': 'ok'}).encode())

        elif parsed.path == '/stats':
            try:
                import chromadb
                from chromadb.config import Settings
                client = chromadb.PersistentClient(
                    path=DB_DIR,
                    settings=Settings(anonymized_telemetry=False),
                )
                collection = client.get_collection("spectre_console")
                meta_file = Path(DB_DIR) / 'build_metadata.json'
                meta = json.loads(meta_file.read_text()) if meta_file.exists() else {}

                stats = {
                    'total_chunks': collection.count(),
                    'built_at': meta.get('built_at', 'unknown'),
                    'categories': meta.get('categories', []),
                }

                self.send_response(200)
                self.send_header('Content-Type', 'application/json')
                self.end_headers()
                self.wfile.write(json.dumps(stats, indent=2).encode())
            except Exception as e:
                self.send_response(500)
                self.send_header('Content-Type', 'application/json')
                self.end_headers()
                self.wfile.write(json.dumps({'error': str(e)}).encode())
        else:
            self.send_response(404)
            self.end_headers()

    def log_message(self, format, *args):
        """Suppress default logging."""
        pass


def main():
    parser = argparse.ArgumentParser(description='Spectre.Console knowledge API server')
    parser.add_argument('--port', type=int, default=8901, help='Port to listen on')
    args = parser.parse_args()

    server = HTTPServer(('127.0.0.1', args.port), QueryHandler)
    print(f"Spectre.Console knowledge server running on http://127.0.0.1:{args.port}")
    print(f"  Query: http://127.0.0.1:{args.port}/query?q=your+question")
    print(f"  Stats: http://127.0.0.1:{args.port}/stats")
    print(f"  Health: http://127.0.0.1:{args.port}/health")

    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nShutting down...")
        server.shutdown()


if __name__ == '__main__':
    main()
