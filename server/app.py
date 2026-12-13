"""
PZ 账号服务（白名单版）
@trace PLAT-004 邮箱/GitHub 身份验证 + 服务端白名单 + 本地存储

规则（2026-12-13 需求）：
  1. 没有注册。账号只能由管理员在服务端用命令添加。
  2. 登录 = 证明「你是这个邮箱 / 这个 GitHub 账号的主人」，不是新建账号。
  3. 白名单与玩家数据只存服务端本地 .store/，不托管到任何第三方。
  4. 客户端只拿 JWT；GitHub PAT 只用于一次身份校验，不落库。

用法：
  python3 app.py add alice@example.com --note "老王"
  python3 app.py add --github octocat --note "老王 GitHub"
  python3 app.py list
  python3 app.py remove alice@example.com
  python3 app.py backup
  python3 app.py serve --port 8787
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import hmac
import json
import os
import re
import secrets
import tarfile
import time
import urllib.error
import urllib.request
from pathlib import Path
from typing import Dict, List, Optional, Tuple

from fastapi import FastAPI, Header, HTTPException, Request
from fastapi.responses import JSONResponse
from pydantic import BaseModel

# ---------------------------------------------------------------- 配置
SECRET = os.environ.get("PZ_SECRET", "dev-secret-change-me")
CODE_TTL = 300
TOKEN_TTL = 7 * 24 * 3600
MAX_ATTEMPTS = 5
RESEND_COOLDOWN = 60
IP_WINDOW_LIMIT = 20
ACCOUNTS_CACHE_TTL = int(os.environ.get("PZ_ACCOUNTS_CACHE_TTL", "30"))

EMAIL_RE = re.compile(r"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$")
GITHUB_RE = re.compile(r"^[A-Za-z0-9](?:[A-Za-z0-9\-]{0,37}[A-Za-z0-9])?$")

BASE_DIR = Path(__file__).resolve().parent

app = FastAPI(title="PZ Auth", version="0.2.0")


# ---------------------------------------------------------------- 基础工具
def b64u(raw: bytes) -> str:
    return base64.urlsafe_b64encode(raw).rstrip(b"=").decode()


def b64u_dec(text: str) -> bytes:
    return base64.urlsafe_b64decode(text + "=" * (-len(text) % 4))


def sign(payload: dict) -> str:
    header = b64u(json.dumps({"alg": "HS256", "typ": "JWT"}, separators=(",", ":")).encode())
    body = b64u(json.dumps(payload, separators=(",", ":")).encode())
    mac = hmac.new(SECRET.encode(), f"{header}.{body}".encode(), hashlib.sha256).digest()
    return f"{header}.{body}.{b64u(mac)}"


def verify_token(token: str) -> dict:
    try:
        header, body, sig = token.split(".")
    except ValueError:
        raise HTTPException(401, "token 格式错误")
    expected = b64u(hmac.new(SECRET.encode(), f"{header}.{body}".encode(), hashlib.sha256).digest())
    if not hmac.compare_digest(sig, expected):
        raise HTTPException(401, "token 签名不匹配")
    data = json.loads(b64u_dec(body))
    if data.get("exp", 0) < time.time():
        raise HTTPException(401, "token 已过期")
    return data


def account_id(kind: str, value: str) -> str:
    return "a_" + hashlib.sha256(f"{kind}:{value.lower()}|pz".encode()).hexdigest()[:12]


# ---------------------------------------------------------------- 存储层（只有本地磁盘）
class Store:
    """
    2026-12-13 需求变更：账号与玩家数据只存服务端本地，不再走 GitHub 仓库。
    理由是自用场景没必要把身份数据托管到第三方；本地一份 JSON，备份就是拷目录。
    """

    def __init__(self, local_dir: Path):
        self.local = local_dir
        self.local.mkdir(parents=True, exist_ok=True)

    def _file(self, path: str) -> Path:
        # data/{id}.json → data_{id}.json，保持单层目录，方便直接 tar；沿用旧命名以兼容已有数据
        return self.local / path.replace("/", "_")

    def read_json(self, path: str) -> Tuple[Optional[dict], Optional[str]]:
        f = self._file(path)
        if not f.exists():
            return None, None
        return json.loads(f.read_text("utf-8")), None

    def write_json(self, path: str, data: dict) -> str:
        text = json.dumps(data, ensure_ascii=False, indent=2, sort_keys=True)
        self._file(path).write_text(text, "utf-8")
        return hashlib.sha256(text.encode()).hexdigest()[:12]


store = Store(BASE_DIR / ".store")


# ---------------------------------------------------------------- 白名单
class Accounts:
    PATH = "accounts.json"

    def __init__(self, backend: Store):
        self.backend = backend
        self._cache: Optional[dict] = None
        self._cache_at = 0.0

    def _load(self) -> dict:
        now = time.time()
        if self._cache is not None and now - self._cache_at < ACCOUNTS_CACHE_TTL:
            return self._cache
        data, _ = self.backend.read_json(self.PATH)
        if not data:
            data = {"version": 1, "accounts": []}
        self._cache, self._cache_at = data, now
        return data

    def _save(self, data: dict) -> str:
        data["version"] = int(data.get("version", 1)) + 1
        sha = self.backend.write_json(self.PATH, data)
        self._cache, self._cache_at = data, time.time()
        return sha

    def find(self, kind: str, value: str) -> Optional[dict]:
        v = value.strip().lower()
        for a in self._load()["accounts"]:
            if a["type"] == kind and a["value"].lower() == v:
                return a
        return None

    def add(self, kind: str, value: str, note: str = "") -> Tuple[bool, dict]:
        value = value.strip()
        if self.find(kind, value) is not None:
            return False, {"reason": "已存在"}
        data = self._load()
        rec = {"id": account_id(kind, value), "type": kind, "value": value.lower(),
               "note": note, "addedAt": time.strftime("%Y-%m-%dT%H:%M:%S")}
        data["accounts"].append(rec)
        self._save(data)
        return True, rec

    def remove(self, kind: str, value: str) -> bool:
        data = self._load()
        v = value.strip().lower()
        before = len(data["accounts"])
        data["accounts"] = [a for a in data["accounts"] if not (a["type"] == kind and a["value"].lower() == v)]
        if len(data["accounts"]) == before:
            return False
        self._save(data)
        return True


accounts = Accounts(store)


# ---------------------------------------------------------------- 验证码与限流
_codes: Dict[str, dict] = {}
_last_sent: Dict[str, float] = {}
_ip_hits: Dict[str, List[float]] = {}


def rate_limit(ip: str) -> None:
    now = time.time()
    hits = [t for t in _ip_hits.get(ip, []) if now - t < 60]
    if len(hits) >= IP_WINDOW_LIMIT:
        raise HTTPException(429, "请求过于频繁")
    hits.append(now)
    _ip_hits[ip] = hits


# ---------------------------------------------------------------- 模型
class EmailReq(BaseModel):
    email: str


class VerifyReq(BaseModel):
    email: str
    code: str


class GithubReq(BaseModel):
    token: str   # 用户的一次性 GitHub PAT，仅用于身份校验，不落库


class ProfileReq(BaseModel):
    data: dict


# ---------------------------------------------------------------- GitHub 身份校验
def github_whoami(pat: str) -> dict:
    """
    只做一件事：拿 PAT 问 GitHub「这是谁」。不用于存储，不落库。
    环境变量 PZ_GITHUB_MOCK=1 时接受 mock:<login>，供离线测试使用。
    """
    if not pat or len(pat) < 8:
        raise HTTPException(400, "token 过短")

    if os.environ.get("PZ_GITHUB_MOCK") == "1":
        if not pat.startswith("mock:"):
            raise HTTPException(400, "PZ_GITHUB_MOCK=1 时只接受 mock:<login> 形式的 token")
        login = pat.split(":", 1)[1]
        return {"login": login, "id": abs(hash(login)) % 10_000_000}

    req = urllib.request.Request("https://api.github.com/user")
    req.add_header("Authorization", f"Bearer {pat}")
    req.add_header("Accept", "application/vnd.github+json")
    try:
        with urllib.request.urlopen(req, timeout=10) as resp:
            return json.loads(resp.read().decode())
    except urllib.error.HTTPError as e:
        raise HTTPException(401 if e.code == 401 else 502, "GitHub 校验失败")
    except urllib.error.URLError:
        raise HTTPException(502, "连不上 GitHub（本机断网？）")


# ---------------------------------------------------------------- 接口
@app.get("/healthz")
def health() -> dict:
    return {"ok": True, "storage": "local", "dir": str(store.local),
            "accounts": len(accounts._load()["accounts"]), "time": int(time.time())}


@app.post("/v1/auth/email/code")
def request_code(req: EmailReq, request: Request) -> dict:
    rate_limit(request.client.host if request.client else "unknown")
    email = req.email.strip().lower()
    if not EMAIL_RE.match(email):
        raise HTTPException(400, "邮箱格式不正确")

    # 白名单前置：不在册连码都不发，不给探路的机会
    if accounts.find("email", email) is None:
        raise HTTPException(403, "该邮箱未授权，请联系管理员添加")

    now = time.time()
    last = _last_sent.get(email, 0)
    if now - last < RESEND_COOLDOWN:
        raise HTTPException(429, f"请 {int(RESEND_COOLDOWN - (now - last))} 秒后再试")

    code = f"{secrets.randbelow(1000000):06d}"
    salt = secrets.token_hex(8)
    _codes[email] = {"hash": hashlib.sha256((code + salt).encode()).hexdigest(),
                     "salt": salt, "exp": now + CODE_TTL, "tries": 0}
    _last_sent[email] = now
    print(f"[邮件] {email} 验证码 {code}（{CODE_TTL}s）", flush=True)
    return {"ok": True, "expiresIn": CODE_TTL, "resendAfter": RESEND_COOLDOWN}


def _issue(acc: dict) -> dict:
    now = int(time.time())
    token = sign({"sub": acc["id"], "kind": acc["type"], "iat": now, "exp": now + TOKEN_TTL})
    return {"ok": True, "token": token, "expiresIn": TOKEN_TTL,
            "account": {"id": acc["id"], "type": acc["type"], "value": acc["value"]}}


@app.post("/v1/auth/email/verify")
def verify_code(req: VerifyReq, request: Request) -> dict:
    rate_limit(request.client.host if request.client else "unknown")
    email = req.email.strip().lower()

    acc = accounts.find("email", email)
    if acc is None:
        raise HTTPException(403, "该邮箱未授权")

    rec = _codes.get(email)
    if rec is None:
        raise HTTPException(400, "请先获取验证码")
    if rec["exp"] < time.time():
        _codes.pop(email, None)
        raise HTTPException(400, "验证码已过期")

    rec["tries"] += 1
    if rec["tries"] > MAX_ATTEMPTS:
        _codes.pop(email, None)
        raise HTTPException(429, "尝试次数过多，请重新获取")

    digest = hashlib.sha256((req.code.strip() + rec["salt"]).encode()).hexdigest()
    if not hmac.compare_digest(digest, rec["hash"]):
        raise HTTPException(401, f"验证码错误（剩余 {MAX_ATTEMPTS - rec['tries']} 次）")

    _codes.pop(email, None)
    return _issue(acc)


@app.post("/v1/auth/github/verify")
def verify_github(req: GithubReq) -> dict:
    who = github_whoami(req.token)
    login = str(who.get("login", ""))
    if not login:
        raise HTTPException(401, "无法识别 GitHub 账号")
    acc = accounts.find("github", login)
    if acc is None:
        raise HTTPException(403, f"GitHub 账号 {login} 未授权，请联系管理员添加")
    return _issue(acc)


def _auth(authorization: Optional[str]) -> dict:
    if not authorization or not authorization.lower().startswith("bearer "):
        raise HTTPException(401, "缺少 Bearer token")
    claims = verify_token(authorization.split(" ", 1)[1].strip())

    # 每次请求回查白名单：删号立即失效，不等票据过期
    if not any(a["id"] == claims["sub"] for a in accounts._load()["accounts"]):
        raise HTTPException(403, "账号已被移除")
    return claims


@app.get("/v1/profile")
def get_profile(authorization: Optional[str] = Header(default=None)) -> JSONResponse:
    claims = _auth(authorization)
    data, _ = store.read_json(f"data/{claims['sub']}.json")
    return JSONResponse({"ok": True, "exists": data is not None, "data": data or {}})


@app.put("/v1/profile")
def put_profile(req: ProfileReq, authorization: Optional[str] = Header(default=None)) -> dict:
    claims = _auth(authorization)
    raw = json.dumps(req.data, ensure_ascii=False)
    if len(raw.encode()) > 512 * 1024:
        raise HTTPException(413, "数据过大（上限 512KB）")
    sha = store.write_json(f"data/{claims['sub']}.json", req.data)
    return {"ok": True, "sha": sha, "bytes": len(raw.encode())}


# ---------------------------------------------------------------- CLI
def main() -> None:
    parser = argparse.ArgumentParser(description="PZ 账号服务（白名单 / 纯本地存储）")
    sub = parser.add_subparsers(dest="cmd", required=True)

    p_add = sub.add_parser("add", help="添加账号到白名单")
    p_add.add_argument("value", help="邮箱地址或 GitHub 用户名")
    p_add.add_argument("--github", action="store_true", help="按 GitHub 用户名添加")
    p_add.add_argument("--note", default="", help="备注")

    p_rm = sub.add_parser("remove", help="从白名单移除")
    p_rm.add_argument("value")
    p_rm.add_argument("--github", action="store_true")

    sub.add_parser("list", help="列出白名单")
    sub.add_parser("backup", help="把 .store 打包成 tar.gz（换机器时带走）")

    p_srv = sub.add_parser("serve", help="启动 HTTP 服务")
    p_srv.add_argument("--host", default="127.0.0.1")
    p_srv.add_argument("--port", type=int, default=8787)

    args = parser.parse_args()

    if args.cmd == "list":
        data = accounts._load()
        print(f"白名单 v{data.get('version', 1)}（{store.local}），共 {len(data['accounts'])} 个账号：")
        for a in data["accounts"]:
            print(f"  [{a['type']:<6}] {a['value']:<32} {a.get('note', '')}")
        return

    if args.cmd == "backup":
        name = f"pz-store-{time.strftime('%Y%m%d-%H%M%S')}.tar.gz"
        out = BASE_DIR / name
        with tarfile.open(out, "w:gz") as tar:
            tar.add(store.local, arcname=".store")
        print(f"已备份 → {out}")
        return

    if args.cmd == "serve":
        print(f"[PZ] 存储：{store.local}（本地磁盘，无外部依赖）")
        import uvicorn
        uvicorn.run(app, host=args.host, port=args.port, log_level="info")
        return

    kind = "github" if args.github else "email"
    value = args.value.strip()
    if kind == "email" and not EMAIL_RE.match(value.lower()):
        raise SystemExit("邮箱格式不正确")
    if kind == "github" and not GITHUB_RE.match(value):
        raise SystemExit("GitHub 用户名格式不正确")

    if args.cmd == "add":
        ok, rec = accounts.add(kind, value, args.note)
        if not ok:
            raise SystemExit(f"添加失败：{value} {rec['reason']}")
        print(f"已添加 [{kind}] {value}  id={rec['id']}")
    else:
        if not accounts.remove(kind, value):
            raise SystemExit(f"移除失败：{value} 不在白名单")
        print(f"已移除 [{kind}] {value}（现有票据将在下次请求时失效）")


if __name__ == "__main__":
    main()
