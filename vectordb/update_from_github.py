#!/usr/bin/env python3
"""
Update the Spectre.Console knowledge base from the GitHub repository.

Checks for changes since the last update and refreshes documentation
from the source code and docs.

Usage:
    python update_from_github.py [--force] [--repo-dir ./spectre_repo]
    python update_from_github.py --check-only  # Just check if update needed
"""

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

import requests


REPO_URL = "https://github.com/spectreconsole/spectre.console.git"
DOCS_URL = "https://spectreconsole.net"
REPO_API = "https://api.github.com/repos/spectreconsole/spectre.console"


def get_last_update_info(db_dir: str) -> dict | None:
    """Read the last build metadata."""
    meta_path = Path(db_dir) / 'build_metadata.json'
    if meta_path.exists():
        return json.loads(meta_path.read_text(encoding='utf-8'))
    return None


def get_last_commit_sha(repo_dir: str) -> str | None:
    """Get the last known commit SHA from the local clone."""
    sha_file = Path(repo_dir) / '.last_commit_sha'
    if sha_file.exists():
        return sha_file.read_text().strip()
    return None


def save_last_commit_sha(repo_dir: str, sha: str):
    """Save the current commit SHA."""
    sha_file = Path(repo_dir) / '.last_commit_sha'
    sha_file.write_text(sha)


def check_if_update_needed(db_dir: str, max_age_days: int = 30) -> dict:
    """Check whether the knowledge base needs updating.

    Returns:
        dict with keys: needs_update (bool), reason (str), details (dict)
    """
    meta = get_last_update_info(db_dir)

    if meta is None:
        return {
            'needs_update': True,
            'reason': 'No existing database found',
            'details': {},
        }

    built_at = datetime.fromisoformat(meta.get('built_at', '2000-01-01T00:00:00+00:00'))
    age = datetime.now(timezone.utc) - built_at

    if age > timedelta(days=max_age_days):
        return {
            'needs_update': True,
            'reason': f'Database is {age.days} days old (max: {max_age_days})',
            'details': {'built_at': meta['built_at'], 'age_days': age.days},
        }

    # Check GitHub for new commits since last build
    try:
        headers = {}
        gh_token = os.environ.get('GITHUB_TOKEN')
        if gh_token:
            headers['Authorization'] = f'token {gh_token}'

        response = requests.get(
            f"{REPO_API}/commits",
            params={'since': meta['built_at'], 'per_page': 1},
            headers=headers,
            timeout=10,
        )

        if response.status_code == 200:
            commits = response.json()
            if commits:
                return {
                    'needs_update': True,
                    'reason': f'New commits found since last build ({meta["built_at"]})',
                    'details': {
                        'latest_commit': commits[0]['sha'][:8],
                        'commit_message': commits[0]['commit']['message'].split('\n')[0],
                    },
                }
        elif response.status_code == 403:
            print("Warning: GitHub API rate limited. Skipping remote check.")

    except requests.RequestException as e:
        print(f"Warning: Could not check GitHub API: {e}")

    return {
        'needs_update': False,
        'reason': f'Database is up to date (built {age.days} days ago)',
        'details': {'built_at': meta['built_at']},
    }


def clone_or_update_repo(repo_dir: str) -> str:
    """Clone or pull the Spectre.Console repository. Returns current commit SHA."""
    repo_path = Path(repo_dir).resolve()

    if repo_path.exists() and (repo_path / '.git').exists():
        print("Updating existing clone...")
        subprocess.run(
            ['git', 'fetch', 'origin'],
            cwd=str(repo_path),
            check=True,
            capture_output=True,
        )
        subprocess.run(
            ['git', 'reset', '--hard', 'origin/main'],
            cwd=str(repo_path),
            check=True,
            capture_output=True,
        )
    else:
        print("Cloning repository...")
        repo_path.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            ['git', 'clone', '--depth', '1', REPO_URL, str(repo_path)],
            check=True,
            capture_output=True,
        )

    # Get current commit SHA
    result = subprocess.run(
        ['git', 'rev-parse', 'HEAD'],
        cwd=str(repo_path),
        check=True,
        capture_output=True,
        text=True,
    )
    sha = result.stdout.strip()
    save_last_commit_sha(str(repo_path), sha)

    return sha


def get_changed_files(repo_dir: str, since_sha: str | None) -> list[str]:
    """Get list of files changed since a given commit."""
    if since_sha is None:
        return ['ALL']  # Full rebuild

    repo_path = Path(repo_dir).resolve()
    try:
        result = subprocess.run(
            ['git', 'diff', '--name-only', since_sha, 'HEAD'],
            cwd=str(repo_path),
            check=True,
            capture_output=True,
            text=True,
        )
        return result.stdout.strip().split('\n') if result.stdout.strip() else []
    except subprocess.CalledProcessError:
        return ['ALL']  # Can't diff, full rebuild


def extract_source_docs(repo_dir: str, knowledge_dir: str):
    """Extract documentation from source code into knowledge files.

    Focuses on:
    - XML doc comments from key public APIs
    - README and docs
    - Example code
    """
    repo_path = Path(repo_dir).resolve()
    knowledge_path = Path(knowledge_dir).resolve()
    source_docs_dir = knowledge_path / 'source'
    source_docs_dir.mkdir(parents=True, exist_ok=True)

    # Extract key interface definitions
    interfaces_to_extract = [
        ('src/Spectre.Console/IAnsiConsole.cs', 'IAnsiConsole'),
        ('src/Spectre.Console/Rendering/IRenderable.cs', 'IRenderable'),
        ('src/Spectre.Console/Rendering/IRenderHook.cs', 'IRenderHook'),
    ]

    source_content = []
    source_content.append("# Key Spectre.Console Source Interfaces\n")
    source_content.append(f"_Extracted from repository at {datetime.now(timezone.utc).isoformat()}_\n")

    for file_path, name in interfaces_to_extract:
        full_path = repo_path / file_path
        if full_path.exists():
            content = full_path.read_text(encoding='utf-8')
            source_content.append(f"\n## {name}\n")
            source_content.append(f"Source: `{file_path}`\n")
            source_content.append(f"```csharp\n{content}\n```\n")

    (source_docs_dir / 'interfaces.md').write_text(
        '\n'.join(source_content), encoding='utf-8'
    )

    # Extract example code
    examples_dir = repo_path / 'examples'
    if examples_dir.exists():
        example_content = []
        example_content.append("# Spectre.Console Official Examples\n")

        for example_dir in sorted(examples_dir.iterdir()):
            if example_dir.is_dir():
                program_file = example_dir / 'Program.cs'
                if not program_file.exists():
                    # Check subdirectories
                    for cs_file in example_dir.rglob('Program.cs'):
                        program_file = cs_file
                        break

                if program_file.exists():
                    code = program_file.read_text(encoding='utf-8')
                    example_content.append(f"\n## {example_dir.name}\n")
                    example_content.append(f"```csharp\n{code}\n```\n")

        if len(example_content) > 1:
            (source_docs_dir / 'examples.md').write_text(
                '\n'.join(example_content), encoding='utf-8'
            )

    print(f"Extracted source documentation to {source_docs_dir}")


def run_update(
    repo_dir: str,
    knowledge_dir: str,
    db_dir: str,
    force: bool = False,
):
    """Run the full update pipeline."""

    # 1. Check if update is needed
    if not force:
        check = check_if_update_needed(db_dir)
        if not check['needs_update']:
            print(f"No update needed: {check['reason']}")
            return False
        print(f"Update needed: {check['reason']}")

    # 2. Clone or update repo
    old_sha = get_last_commit_sha(repo_dir)
    new_sha = clone_or_update_repo(repo_dir)
    print(f"Repository at commit: {new_sha[:8]}")

    # 3. Check what changed
    if old_sha and old_sha != new_sha:
        changed = get_changed_files(repo_dir, old_sha)
        print(f"Changed files: {len(changed)}")

        # Check if any relevant files changed
        relevant_patterns = [
            r'^src/Spectre\.Console/',
            r'^docs/',
            r'^examples/',
            r'^README',
        ]
        relevant_changes = [
            f for f in changed
            if f == 'ALL' or any(re.match(p, f) for p in relevant_patterns)
        ]

        if not relevant_changes and not force:
            print("No relevant changes detected. Skipping rebuild.")
            return False

    # 4. Extract documentation from source
    extract_source_docs(repo_dir, knowledge_dir)

    # 5. Rebuild vector database
    print("\nRebuilding vector database...")
    # Import and run the build script
    sys.path.insert(0, str(Path(__file__).parent))
    from build_vectordb import build_database
    build_database(knowledge_dir, db_dir)

    print(f"\nUpdate complete! Commit: {new_sha[:8]}")
    return True


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Update Spectre.Console knowledge base from GitHub')
    parser.add_argument('--repo-dir',
                        default=str(Path(__file__).parent / 'spectre_repo'),
                        help='Path to clone/update repository')
    parser.add_argument('--knowledge-dir',
                        default=str(Path(__file__).parent.parent / 'knowledge'),
                        help='Path to knowledge directory')
    parser.add_argument('--db-dir',
                        default=str(Path(__file__).parent / 'chroma_data'),
                        help='Path to ChromaDB storage')
    parser.add_argument('--force', action='store_true',
                        help='Force update even if not needed')
    parser.add_argument('--check-only', action='store_true',
                        help='Only check if update is needed')
    parser.add_argument('--max-age-days', type=int, default=30,
                        help='Maximum age in days before forcing update')
    args = parser.parse_args()

    if args.check_only:
        result = check_if_update_needed(args.db_dir, args.max_age_days)
        print(json.dumps(result, indent=2))
        sys.exit(0 if not result['needs_update'] else 1)

    run_update(
        repo_dir=args.repo_dir,
        knowledge_dir=args.knowledge_dir,
        db_dir=args.db_dir,
        force=args.force,
    )
