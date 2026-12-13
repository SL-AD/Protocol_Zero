#!/usr/bin/env bash
# 白名单版端到端冒烟：未授权拒绝 -> 命令加白 -> 邮箱换票 -> GitHub 加白换票 -> 删号即时失效
# 注意：GitHub 登录用例会用 mock:login。服务端需以 PZ_GITHUB_MOCK=1 启动，
#       否则会真调 api.github.com 并因 token 无效而 401。
set -uo pipefail

BASE="${BASE:-http://127.0.0.1:8787}"
EMAIL="player$(date +%s)@example.com"
GH="octo$(date +%s)"
PASS=0; FAIL=0

check() {
  if [ "$2" = "$3" ]; then echo "  [PASS] $1 (HTTP $3)"; PASS=$((PASS+1));
  else echo "  [FAIL] $1: 期望 $2 实际 $3"; FAIL=$((FAIL+1)); fi
}

jqs() { python3 -c "import json;d=json.load(open('$1'));print(d$2)" 2>/dev/null || echo ""; }

echo "== PZ 白名单账号服务 / 端到端冒烟 =="
echo "目标: $BASE"
echo "测试邮箱: $EMAIL   GitHub: $GH"

echo
echo "-- 1. 健康检查（应 0 个账号） --"
code=$(curl -s -o /tmp/h.json -w '%{http_code}' "$BASE/healthz")
check "healthz" 200 "$code"; cat /tmp/h.json; echo

echo
echo "-- 2. 未授权邮箱请求验证码 -> 403 --"
code=$(curl -s -o /tmp/a.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/code" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\"}")
check "未授权邮箱拒绝" 403 "$code"; cat /tmp/a.json; echo

echo
echo "-- 3. 服务端命令加白名单 --"
python3 app.py add "$EMAIL" --note "冲哥" || true
python3 app.py add --github "$GH" --note "冲哥 GitHub" || true
echo "  当前白名单："
python3 app.py list

echo
echo "-- 4. 加白后请求验证码 -> 200 --"
code=$(curl -s -o /tmp/b.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/code" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\"}")
check "已授权邮箱发码" 200 "$code"; cat /tmp/b.json; echo

echo
echo "-- 5. 60 秒内重发 -> 429 --"
code=$(curl -s -o /tmp/c.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/code" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\"}")
check "重发限流" 429 "$code"; cat /tmp/c.json; echo

echo
echo "-- 6. 错误验证码 -> 401 --"
code=$(curl -s -o /tmp/d.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/verify" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"code\":\"000000\"}")
check "错误码拒绝" 401 "$code"; cat /tmp/d.json; echo

echo
echo "-- 7. 正确验证码换票 --"
CODE=$(grep -oE '验证码 [0-9]{6}' run.log | tail -1 | grep -oE '[0-9]{6}')
[ -z "$CODE" ] && { echo "  [FAIL] 日志里没拿到验证码"; FAIL=$((FAIL+1)); exit 1; }
echo "  日志取到验证码: $CODE"
code=$(curl -s -o /tmp/e.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/verify" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"code\":\"$CODE\"}")
check "邮箱换票" 200 "$code"
TOKEN=$(jqs /tmp/e.json "['token']")
echo "  account=$(jqs /tmp/e.json "['account']['id']")"

echo
echo "-- 8. 未带票据读数据 -> 401 --"
code=$(curl -s -o /tmp/f.json -w '%{http_code}' "$BASE/v1/profile")
check "未授权读取" 401 "$code"

echo
echo "-- 9. 写 / 读 profile --"
code=$(curl -s -o /tmp/g.json -w '%{http_code}' -X PUT "$BASE/v1/profile" \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"data":{"cardLevel":2,"plugins":["pz.sample.greeter"]}}')
check "写入 profile" 200 "$code"
code=$(curl -s -o /tmp/i.json -w '%{http_code}' "$BASE/v1/profile" -H "Authorization: Bearer $TOKEN")
check "读取 profile" 200 "$code"
python3 -c "
import json;d=json.load(open('/tmp/i.json'))['data']
assert d['cardLevel']==2, d
print('  [PASS] 数据一致 cardLevel=2')"

echo
echo "-- 10. 未授权的 GitHub 账号 -> 403 --"
code=$(curl -s -o /tmp/j.json -w '%{http_code}' -X POST "$BASE/v1/auth/github/verify" \
  -H 'Content-Type: application/json' -d '{"token":"mock:stranger"}')
check "未授权 GitHub 拒绝" 403 "$code"; cat /tmp/j.json; echo

echo
echo "-- 11. 已授权的 GitHub 账号 -> 200 --"
code=$(curl -s -o /tmp/k.json -w '%{http_code}' -X POST "$BASE/v1/auth/github/verify" \
  -H 'Content-Type: application/json' -d "{\"token\":\"mock:$GH\"}")
check "GitHub 换票" 200 "$code"
echo "  account=$(jqs /tmp/k.json "['account']['value']")"

echo
echo "-- 12. 移除邮箱账号，旧票据应立刻 403 --"
python3 app.py remove "$EMAIL"
code=$(curl -s -o /tmp/l.json -w '%{http_code}' "$BASE/v1/profile" -H "Authorization: Bearer $TOKEN")
check "删号后旧票据失效" 403 "$code"; cat /tmp/l.json; echo

echo
echo "-- 13. 被删邮箱再请求验证码 -> 403 --"
code=$(curl -s -o /tmp/m.json -w '%{http_code}' -X POST "$BASE/v1/auth/email/code" \
  -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\"}")
check "删号后拒绝发码" 403 "$code"

echo
echo "=================================="
echo "结果: PASS=$PASS FAIL=$FAIL"
[ "$FAIL" -eq 0 ] && echo "结论: 全部通过" || echo "结论: 有失败项"
exit 0
