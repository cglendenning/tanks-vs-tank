import argparse
import http.server
import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
KEYS_DIR = REPO_ROOT / "keys"
QUEUE_PATH = REPO_ROOT / "scripts" / "organic-queue.json"
HISTORY_PATH = REPO_ROOT / "scripts" / "organic-history.json"
YOUTUBE_CRED_PATH = Path.home() / ".config" / "tread-shred" / "youtube-oauth.json"
YOUTUBE_SCOPE = "https://www.googleapis.com/auth/youtube.upload"
YOUTUBE_TOKEN_URL = "https://oauth2.googleapis.com/token"
YOUTUBE_UPLOAD_URL = "https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status"


def load_json(path, default):
    if not path.exists():
        return default
    return json.loads(path.read_text(encoding="utf-8"))


def save_json(path, payload):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def select_next_post(queue, history, requested_id=None):
    posts = queue["posts"]
    if requested_id:
        for post in posts:
            if post["id"] == requested_id:
                return post
        raise SystemExit(f"Post id not found: {requested_id}")

    posted_counts = {post["id"]: 0 for post in posts}
    last_posted_id = history[-1]["post_id"] if history else None
    for entry in history:
        pid = entry.get("post_id")
        if pid in posted_counts:
            posted_counts[pid] += 1

    ranked = sorted(
        posts,
        key=lambda p: (posted_counts[p["id"]], 1 if p["id"] == last_posted_id else 0)
    )
    return ranked[0]


def resolve_video_path(post):
    video_path = (REPO_ROOT / post["video"]).resolve()
    if not video_path.is_file():
        raise SystemExit(f"Missing video file: {video_path}")
    return video_path


def load_youtube_credentials():
    env_client_id = os.environ.get("YOUTUBE_CLIENT_ID")
    env_client_secret = os.environ.get("YOUTUBE_CLIENT_SECRET")
    env_refresh_token = os.environ.get("YOUTUBE_REFRESH_TOKEN")
    if env_client_id and env_client_secret and env_refresh_token:
        return {
            "client_id": env_client_id,
            "client_secret": env_client_secret,
            "refresh_token": env_refresh_token
        }
    if YOUTUBE_CRED_PATH.is_file():
        return json.loads(YOUTUBE_CRED_PATH.read_text(encoding="utf-8"))
    raise SystemExit(
        f"YouTube OAuth credentials not found. Set YOUTUBE_CLIENT_ID / YOUTUBE_CLIENT_SECRET / "
        f"YOUTUBE_REFRESH_TOKEN or run: python3 scripts/publish-organic.py --auth-youtube"
    )


def request_youtube_access_token(creds):
    body = urllib.parse.urlencode({
        "client_id": creds["client_id"],
        "client_secret": creds["client_secret"],
        "refresh_token": creds["refresh_token"],
        "grant_type": "refresh_token"
    }).encode("utf-8")
    req = urllib.request.Request(
        YOUTUBE_TOKEN_URL,
        data=body,
        headers={"Content-Type": "application/x-www-form-urlencoded"},
        method="POST"
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    return data["access_token"]


def upload_to_youtube(post, video_path, privacy):
    creds = load_youtube_credentials()
    access_token = request_youtube_access_token(creds)
    video_bytes = video_path.read_bytes()
    metadata = json.dumps({
        "snippet": {
            "title": post["title"][:100],
            "description": post["description"],
            "tags": post.get("tags", []),
            "categoryId": "20"
        },
        "status": {
            "privacyStatus": privacy,
            "selfDeclaredMadeForKids": False
        }
    }).encode("utf-8")

    init_req = urllib.request.Request(
        YOUTUBE_UPLOAD_URL,
        data=metadata,
        headers={
            "Authorization": f"Bearer {access_token}",
            "Content-Type": "application/json; charset=UTF-8",
            "X-Upload-Content-Length": str(len(video_bytes)),
            "X-Upload-Content-Type": "video/mp4"
        },
        method="POST"
    )
    with urllib.request.urlopen(init_req, timeout=60) as init_resp:
        upload_url = init_resp.headers.get("Location")
    if not upload_url:
        raise SystemExit("YouTube API did not return a resumable upload Location header")

    put_req = urllib.request.Request(
        upload_url,
        data=video_bytes,
        headers={
            "Authorization": f"Bearer {access_token}",
            "Content-Type": "video/mp4",
            "Content-Length": str(len(video_bytes))
        },
        method="PUT"
    )
    with urllib.request.urlopen(put_req, timeout=300) as put_resp:
        result = json.loads(put_resp.read().decode("utf-8"))
    video_id = result["id"]
    return f"https://youtube.com/shorts/{video_id}", video_id


def send_to_webhook(post, video_path, webhook_url, youtube_url=None):
    payload = json.dumps({
        "post_id": post["id"],
        "hook_angle": post["hook_angle"],
        "title": post["title"],
        "description": post["description"],
        "tags": post.get("tags", []),
        "video_path": str(video_path),
        "video_bytes": video_path.stat().st_size,
        "youtube_url": youtube_url,
        "published_at": datetime.now(timezone.utc).isoformat()
    }).encode("utf-8")
    req = urllib.request.Request(
        webhook_url,
        data=payload,
        headers={"Content-Type": "application/json"},
        method="POST"
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        return resp.status


def load_client_secrets_file():
    candidates = [KEYS_DIR / "client_secrets.json"]
    if KEYS_DIR.is_dir():
        candidates.extend(sorted(KEYS_DIR.glob("client_secret*.json")))
    for path in candidates:
        if path.is_file():
            raw = json.loads(path.read_text(encoding="utf-8"))
            section = raw.get("installed") or raw.get("web") or raw
            if section.get("client_id") and section.get("client_secret"):
                return section["client_id"], section["client_secret"], path
    return None, None, None


def run_youtube_oauth_setup(client_id=None, client_secret=None, auth_code=None, loopback_port=8765):
    if not client_id or not client_secret:
        file_id, file_secret, _ = load_client_secrets_file()
        client_id = client_id or file_id
        client_secret = client_secret or file_secret
    if not client_id or not client_secret:
        raise SystemExit("No OAuth client JSON found in keys/ and no --client-id/--client-secret supplied.")

    if auth_code:
        exchange_youtube_auth_code(client_id, client_secret, auth_code, f"http://127.0.0.1:{loopback_port}")
        return

    received = {"code": None, "error": None}

    class CallbackHandler(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            query = urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)
            received["code"] = (query.get("code") or [None])[0]
            received["error"] = (query.get("error") or [None])[0]
            body = b"<html><body style='font-family:system-ui;padding:40px'><h2>Tread Shred YouTube Publishing Connected</h2><p>You can close this tab and return to Antigravity.</p></body></html>"
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def log_message(self, format, *args):
            return

    server = http.server.HTTPServer(("127.0.0.1", loopback_port), CallbackHandler)
    actual_port = server.server_address[1]
    redirect_uri = f"http://127.0.0.1:{actual_port}"
    params = urllib.parse.urlencode({
        "client_id": client_id,
        "redirect_uri": redirect_uri,
        "response_type": "code",
        "scope": YOUTUBE_SCOPE,
        "access_type": "offline",
        "prompt": "consent"
    })
    consent_url = f"https://accounts.google.com/o/oauth2/v2/auth?{params}"
    print(f"AUTH_URL={consent_url}", flush=True)
    server.timeout = 300
    while received["code"] is None and received["error"] is None:
        server.handle_request()
    server.server_close()

    if received["error"] or not received["code"]:
        raise SystemExit(f"YouTube OAuth failed: {received['error'] or 'no authorization code received'}")
    exchange_youtube_auth_code(client_id, client_secret, received["code"], redirect_uri)


def exchange_youtube_auth_code(client_id, client_secret, auth_code, redirect_uri):
    body = urllib.parse.urlencode({
        "code": auth_code,
        "client_id": client_id,
        "client_secret": client_secret,
        "redirect_uri": redirect_uri,
        "grant_type": "authorization_code"
    }).encode("utf-8")
    req = urllib.request.Request(
        YOUTUBE_TOKEN_URL,
        data=body,
        headers={"Content-Type": "application/x-www-form-urlencoded"},
        method="POST"
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        token_data = json.loads(resp.read().decode("utf-8"))
    if "refresh_token" not in token_data:
        raise SystemExit("OAuth response did not include refresh_token; re-run with prompt=consent.")
    save_json(YOUTUBE_CRED_PATH, {
        "client_id": client_id,
        "client_secret": client_secret,
        "refresh_token": token_data["refresh_token"]
    })
    os.chmod(YOUTUBE_CRED_PATH, 0o600)
    print(f"Saved YouTube OAuth refresh token to {YOUTUBE_CRED_PATH}", flush=True)


def record_history(history, post, target, result_url):
    history.append({
        "post_id": post["id"],
        "hook_angle": post["hook_angle"],
        "target": target,
        "url": result_url,
        "published_at": datetime.now(timezone.utc).isoformat()
    })
    save_json(HISTORY_PATH, history)


def main():
    parser = argparse.ArgumentParser(description="Automated organic distribution runner for Tread Shred")
    parser.add_argument("--status", action="store_true")
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--target", choices=["youtube", "webhook", "all"], default="youtube")
    parser.add_argument("--post-id")
    parser.add_argument("--privacy", choices=["public", "unlisted", "private"], default="public")
    parser.add_argument("--webhook-url", default=os.environ.get("ORGANIC_WEBHOOK_URL"))
    parser.add_argument("--auth-youtube", action="store_true")
    parser.add_argument("--client-id")
    parser.add_argument("--client-secret")
    parser.add_argument("--auth-code")
    parser.add_argument("--port", type=int, default=8765)
    args = parser.parse_args()

    if args.auth_youtube:
        run_youtube_oauth_setup(args.client_id, args.client_secret, args.auth_code, args.port)
        return

    queue = load_json(QUEUE_PATH, {})
    history = load_json(HISTORY_PATH, [])
    post = select_next_post(queue, history, args.post_id)
    video_path = resolve_video_path(post)

    if args.status:
        print(json.dumps({
            "cadence": queue.get("cadence"),
            "total_posts_in_queue": len(queue.get("posts", [])),
            "published_count": len(history),
            "youtube_configured": YOUTUBE_CRED_PATH.is_file() or bool(os.environ.get("YOUTUBE_REFRESH_TOKEN")),
            "webhook_configured": bool(args.webhook_url),
            "next_post": {
                "id": post["id"],
                "hook_angle": post["hook_angle"],
                "title": post["title"],
                "video": str(video_path),
                "video_mb": round(video_path.stat().st_size / (1024 * 1024), 2)
            }
        }, indent=2))
        return

    if args.dry_run:
        print(json.dumps({
            "dry_run": True,
            "target": args.target,
            "privacy": args.privacy,
            "post_id": post["id"],
            "hook_angle": post["hook_angle"],
            "title": post["title"],
            "description": post["description"],
            "tags": post["tags"],
            "video": str(video_path),
            "video_mb": round(video_path.stat().st_size / (1024 * 1024), 2)
        }, indent=2))
        return

    youtube_url = None
    if args.target in ("youtube", "all"):
        youtube_url, _ = upload_to_youtube(post, video_path, args.privacy)
        record_history(history, post, "youtube", youtube_url)
        print(f"Published YouTube Short: {youtube_url}")

    if args.target in ("webhook", "all"):
        if not args.webhook_url:
            raise SystemExit("Set ORGANIC_WEBHOOK_URL or pass --webhook-url")
        status = send_to_webhook(post, video_path, args.webhook_url, youtube_url)
        record_history(history, post, "webhook", f"http-{status}")
        print(f"Dispatched webhook payload (HTTP {status})")


if __name__ == "__main__":
    main()
