import argparse
import http.server
import importlib.util
import json
import os
import sys
import tempfile
import time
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
DEFAULT_MAX_DAILY_YOUTUBE = 3


def load_json(path, default):
    if not path.exists():
        return default
    return json.loads(path.read_text(encoding="utf-8"))


def save_json(path, payload):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def load_renderer():
    spec = importlib.util.spec_from_file_location("render_organic_short", str(REPO_ROOT / "scripts" / "render-organic-short.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def count_posts_today(history, target):
    today = datetime.now(timezone.utc).date().isoformat()
    return sum(
        1 for entry in history
        if entry.get("target") == target and str(entry.get("published_at", "")).startswith(today)
    )


def select_next_post(queue, history, requested_id=None):
    posts = queue["posts"]
    posted_counts = {post["id"]: 0 for post in posts}
    last_posted_id = history[-1]["post_id"] if history else None
    last_persona = None
    if last_posted_id:
        for post in posts:
            if post["id"] == last_posted_id:
                last_persona = post.get("persona")
                break
    for entry in history:
        pid = entry.get("post_id")
        if pid in posted_counts:
            posted_counts[pid] += 1

    if requested_id:
        for post in posts:
            if post["id"] == requested_id:
                return post, posted_counts[post["id"]]
        raise SystemExit(f"Post id not found: {requested_id}")

    ranked = sorted(
        posts,
        key=lambda p: (
            posted_counts[p["id"]],
            1 if p["id"] == last_posted_id else 0,
            1 if last_persona and p.get("persona") == last_persona else 0
        )
    )
    chosen = ranked[0]
    return chosen, posted_counts[chosen["id"]]


def prepare_video(post, cycle, temp_dir):
    if post.get("segments"):
        renderer = load_renderer()
        out_path = Path(temp_dir) / f"{post['id']}-c{cycle}.mp4"
        return renderer.render_short(post, out_path, cycle=cycle), True
    video_path = (REPO_ROOT / post["video"]).resolve()
    if not video_path.is_file():
        raise SystemExit(f"Missing video file: {video_path}")
    return video_path, False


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
        "YouTube OAuth credentials not found. Set YOUTUBE_CLIENT_ID / YOUTUBE_CLIENT_SECRET / "
        "YOUTUBE_REFRESH_TOKEN or run: python3 scripts/publish-organic.py --auth-youtube"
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


def upload_to_instagram_reels(post, public_video_url):
    ig_user_id = os.environ.get("IG_USER_ID")
    ig_token = os.environ.get("IG_ACCESS_TOKEN")
    if not ig_user_id or not ig_token:
        raise SystemExit("Set IG_USER_ID and IG_ACCESS_TOKEN for Instagram Reels publishing")
    caption = f"{post['title'].replace(' #Shorts', '')}\n\n{post['description']}"[:2200]
    create_body = urllib.parse.urlencode({
        "media_type": "REELS",
        "video_url": public_video_url,
        "caption": caption,
        "share_to_feed": "true",
        "access_token": ig_token
    }).encode("utf-8")
    create_req = urllib.request.Request(
        f"https://graph.facebook.com/v21.0/{ig_user_id}/media",
        data=create_body,
        method="POST"
    )
    with urllib.request.urlopen(create_req, timeout=60) as resp:
        creation_id = json.loads(resp.read().decode("utf-8"))["id"]

    for _ in range(30):
        status_url = f"https://graph.facebook.com/v21.0/{creation_id}?fields=status_code&access_token={urllib.parse.quote(ig_token)}"
        with urllib.request.urlopen(status_url, timeout=30) as sresp:
            code = json.loads(sresp.read().decode("utf-8")).get("status_code")
        if code == "FINISHED":
            break
        if code == "ERROR":
            raise SystemExit(f"Instagram Reels container processing failed for {creation_id}")
        time.sleep(5)

    pub_body = urllib.parse.urlencode({
        "creation_id": creation_id,
        "access_token": ig_token
    }).encode("utf-8")
    pub_req = urllib.request.Request(
        f"https://graph.facebook.com/v21.0/{ig_user_id}/media_publish",
        data=pub_body,
        method="POST"
    )
    with urllib.request.urlopen(pub_req, timeout=60) as presp:
        media_id = json.loads(presp.read().decode("utf-8"))["id"]
    return f"https://www.instagram.com/reel/{media_id}/", media_id


def upload_to_tiktok(post, video_path):
    token = os.environ.get("TIKTOK_ACCESS_TOKEN")
    if not token:
        raise SystemExit("Set TIKTOK_ACCESS_TOKEN for TikTok publishing")
    video_bytes = video_path.read_bytes()
    size = len(video_bytes)
    init_payload = json.dumps({
        "post_info": {
            "title": post["title"].replace("#Shorts", "#gaming")[:150],
            "privacy_level": "PUBLIC_TO_EVERYONE",
            "disable_duet": False,
            "disable_comment": False,
            "disable_stitch": False
        },
        "source_info": {
            "source": "FILE_UPLOAD",
            "video_size": size,
            "chunk_size": size,
            "total_chunk_count": 1
        }
    }).encode("utf-8")
    init_req = urllib.request.Request(
        "https://open.tiktokapis.com/v2/post/publish/video/init/",
        data=init_payload,
        headers={
            "Authorization": f"Bearer {token}",
            "Content-Type": "application/json; charset=UTF-8"
        },
        method="POST"
    )
    with urllib.request.urlopen(init_req, timeout=60) as resp:
        data = json.loads(resp.read().decode("utf-8"))["data"]
    upload_url = data["upload_url"]
    publish_id = data["publish_id"]

    put_req = urllib.request.Request(
        upload_url,
        data=video_bytes,
        headers={
            "Content-Type": "video/mp4",
            "Content-Length": str(size),
            "Content-Range": f"bytes 0-{size - 1}/{size}"
        },
        method="PUT"
    )
    urllib.request.urlopen(put_req, timeout=300).read()
    return f"tiktok:{publish_id}", publish_id


def upload_to_bluesky(post, video_path):
    handle = os.environ.get("BSKY_HANDLE")
    password = os.environ.get("BSKY_APP_PASSWORD")
    if not handle or not password:
        raise SystemExit("Set BSKY_HANDLE and BSKY_APP_PASSWORD for Bluesky publishing")
    session_req = urllib.request.Request(
        "https://bsky.social/xrpc/com.atproto.server.createSession",
        data=json.dumps({"identifier": handle, "password": password}).encode("utf-8"),
        headers={"Content-Type": "application/json"},
        method="POST"
    )
    with urllib.request.urlopen(session_req, timeout=30) as resp:
        session = json.loads(resp.read().decode("utf-8"))
    did = session["did"]
    jwt = session["accessJwt"]

    auth_req = urllib.request.Request(
        f"https://bsky.social/xrpc/com.atproto.server.getServiceAuth?aud=did:web:video.bsky.app&lxm=app.bsky.video.uploadVideo",
        headers={"Authorization": f"Bearer {jwt}"}
    )
    with urllib.request.urlopen(auth_req, timeout=30) as resp:
        service_token = json.loads(resp.read().decode("utf-8"))["token"]

    video_bytes = video_path.read_bytes()
    up_url = f"https://video.bsky.app/xrpc/app.bsky.video.uploadVideo?did={urllib.parse.quote(did)}&name={urllib.parse.quote(video_path.name)}"
    up_req = urllib.request.Request(
        up_url,
        data=video_bytes,
        headers={
            "Authorization": f"Bearer {service_token}",
            "Content-Type": "video/mp4",
            "Content-Length": str(len(video_bytes))
        },
        method="POST"
    )
    with urllib.request.urlopen(up_req, timeout=300) as resp:
        job_id = json.loads(resp.read().decode("utf-8"))["jobId"]

    blob = None
    for _ in range(36):
        st_req = urllib.request.Request(
            f"https://video.bsky.app/xrpc/app.bsky.video.getJobStatus?jobId={urllib.parse.quote(job_id)}",
            headers={"Authorization": f"Bearer {service_token}"}
        )
        with urllib.request.urlopen(st_req, timeout=30) as resp:
            job = json.loads(resp.read().decode("utf-8"))["jobStatus"]
        if job.get("blob"):
            blob = job["blob"]
            break
        if job.get("state") == "JOB_STATE_FAILED":
            raise SystemExit(f"Bluesky video processing failed: {job.get('error')}")
        time.sleep(5)
    if not blob:
        raise SystemExit("Bluesky video processing timed out")

    clean_title = post["title"].replace(" #Shorts", "")
    text = f"{clean_title}\n\niOS: https://apps.apple.com/app/id1403763343\nAndroid: https://play.google.com/store/apps/details?id=com.tgts.tankkvstank\n#TreadShred #OfflineGames #NoAds"[:300]
    record = {
        "$type": "app.bsky.feed.post",
        "text": text,
        "createdAt": datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
        "embed": {
            "$type": "app.bsky.embed.video",
            "video": blob,
            "aspectRatio": {"width": 1080, "height": 1920}
        }
    }
    post_req = urllib.request.Request(
        "https://bsky.social/xrpc/com.atproto.repo.createRecord",
        data=json.dumps({"repo": did, "collection": "app.bsky.feed.post", "record": record}).encode("utf-8"),
        headers={"Authorization": f"Bearer {jwt}", "Content-Type": "application/json"},
        method="POST"
    )
    with urllib.request.urlopen(post_req, timeout=30) as resp:
        uri = json.loads(resp.read().decode("utf-8"))["uri"]
    rkey = uri.rsplit("/", 1)[-1]
    return f"https://bsky.app/profile/{handle}/post/{rkey}", uri


def send_to_webhook(post, video_path, webhook_url, youtube_url=None):
    payload = json.dumps({
        "post_id": post["id"],
        "persona": post.get("persona"),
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


def record_history(history, post, target, result_url, cycle):
    history.append({
        "post_id": post["id"],
        "persona": post.get("persona"),
        "hook_angle": post["hook_angle"],
        "cycle": cycle,
        "target": target,
        "url": result_url,
        "published_at": datetime.now(timezone.utc).isoformat()
    })
    save_json(HISTORY_PATH, history)


def has_local_youtube_creds():
    try:
        return YOUTUBE_CRED_PATH.is_file()
    except OSError:
        return False


def configured_channels(webhook_url):
    channels = []
    if bool(os.environ.get("YOUTUBE_REFRESH_TOKEN")) or has_local_youtube_creds():
        channels.append("youtube")
    if os.environ.get("BSKY_HANDLE") and os.environ.get("BSKY_APP_PASSWORD"):
        channels.append("bluesky")
    if os.environ.get("TIKTOK_ACCESS_TOKEN"):
        channels.append("tiktok")
    if os.environ.get("IG_USER_ID") and os.environ.get("IG_ACCESS_TOKEN"):
        channels.append("instagram")
    if webhook_url:
        channels.append("webhook")
    return channels


def main():
    parser = argparse.ArgumentParser(description="Automated multi-platform organic distribution runner for Tread Shred")
    parser.add_argument("--status", action="store_true")
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--target", choices=["auto", "youtube", "bluesky", "tiktok", "instagram", "webhook", "all"], default="auto")
    parser.add_argument("--post-id")
    parser.add_argument("--privacy", choices=["public", "unlisted", "private"], default="public")
    parser.add_argument("--webhook-url", default=os.environ.get("ORGANIC_WEBHOOK_URL"))
    parser.add_argument("--public-video-url", default=os.environ.get("IG_PUBLIC_VIDEO_URL", "https://raw.githubusercontent.com/cglendenning/tanks-vs-tank/main/Store/media/2.0.7/creatives/ad-30s-portrait.mp4"))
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
    post, cycle = select_next_post(queue, history, args.post_id)
    active = configured_channels(args.webhook_url)
    max_daily_yt = int(queue.get("cadence", {}).get("max_daily_youtube", DEFAULT_MAX_DAILY_YOUTUBE))
    yt_today = count_posts_today(history, "youtube")

    if args.status:
        print(json.dumps({
            "cadence": queue.get("cadence"),
            "total_unique_recipes": len(queue.get("posts", [])),
            "published_count": len(history),
            "youtube_published_today_utc": yt_today,
            "youtube_daily_cap": max_daily_yt,
            "configured_channels": active,
            "next_post": {
                "id": post["id"],
                "persona": post.get("persona"),
                "hook_angle": post["hook_angle"],
                "cycle": cycle,
                "title": post["title"],
                "renders_on_the_fly": bool(post.get("segments"))
            }
        }, indent=2))
        return

    with tempfile.TemporaryDirectory(prefix="ts-organic-") as temp_dir:
        video_path, generated = prepare_video(post, cycle, temp_dir)
        targets = active if args.target in ("auto", "all") else [args.target]
        if not targets:
            raise SystemExit("No publishing channels configured.")

        if args.dry_run:
            print(json.dumps({
                "dry_run": True,
                "targets": targets,
                "post_id": post["id"],
                "persona": post.get("persona"),
                "cycle": cycle,
                "title": post["title"],
                "generated_on_the_fly": generated,
                "video_mb": round(video_path.stat().st_size / (1024 * 1024), 2)
            }, indent=2))
            return

        youtube_url = None
        if "youtube" in targets:
            if yt_today >= max_daily_yt:
                print(f"Skipping YouTube: reached daily safety cap ({yt_today}/{max_daily_yt} UTC)")
            else:
                youtube_url, _ = upload_to_youtube(post, video_path, args.privacy)
                record_history(history, post, "youtube", youtube_url, cycle)
                print(f"Published YouTube Short: {youtube_url}", flush=True)

        if "bluesky" in targets:
            bsky_url, _ = upload_to_bluesky(post, video_path)
            record_history(history, post, "bluesky", bsky_url, cycle)
            print(f"Published Bluesky video: {bsky_url}", flush=True)

        if "tiktok" in targets:
            tt_url, _ = upload_to_tiktok(post, video_path)
            record_history(history, post, "tiktok", tt_url, cycle)
            print(f"Published TikTok video: {tt_url}", flush=True)

        if "instagram" in targets:
            ig_url, _ = upload_to_instagram_reels(post, args.public_video_url)
            record_history(history, post, "instagram", ig_url, cycle)
            print(f"Published Instagram Reel: {ig_url}", flush=True)

        if "webhook" in targets and args.webhook_url:
            status = send_to_webhook(post, video_path, args.webhook_url, youtube_url)
            record_history(history, post, "webhook", f"http-{status}", cycle)
            print(f"Dispatched webhook payload (HTTP {status})", flush=True)


if __name__ == "__main__":
    main()
