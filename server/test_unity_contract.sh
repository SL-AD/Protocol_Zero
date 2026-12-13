#!/usr/bin/env bash
# 契约测试：请求体结构与 Assets/_Project/Scripts/Pz.Game/Auth/AuthModels.cs 完全一致
# 目的不是再测一遍业务，而是证明 Unity 端序列化出来的字段名/嵌套结构与服务端对得上
set -u
BASE="${BASE:-http://127.0.0.1:8787}"
PASS=0; FAIL=0
ok(){ echo "[PASS] $1"; PASS=$((PASS+1)); }
no(){ echo "[FAIL] $1"; FAIL=$((FAIL+1)); }

EMAIL="unity@test.local"
TOKEN=""

# 1) 发码（EmailCodeRequest { email }）
CODE_JSON=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$BASE/v1/auth/email/code" \
  -H "Content-Type: application/json" --data "{\"email\":\"$EMAIL\"}")
[ "$CODE_JSON" = "200" ] && ok "EmailCodeRequest 结构被接受" || no "EmailCodeRequest 被拒: $CODE_JSON"

# 2) 验证（EmailVerifyRequest { email, code }）
CODE=$(grep -o "验证码 [0-9]\{6\}" run.log | tail -1 | grep -o "[0-9]\{6\}")
if [ -z "$CODE" ]; then echo "[SKIP] 未从日志取到验证码"; else
  BODY=$(curl -s -X POST "$BASE/v1/auth/email/verify" \
    -H "Content-Type: application/json" --data "{\"email\":\"$EMAIL\",\"code\":\"$CODE\"}")
  TOKEN=$(echo "$BODY" | python3 -c "import sys,json;print(json.load(sys.stdin).get('token',''))")
  echo "$BODY" | python3 -c "
import sys,json
d=json.load(sys.stdin)
assert d['ok'] is True
assert isinstance(d['expiresIn'], int)
a=d['account']; assert a['id'] and a['type']=='email' and a['value']
" && ok "AuthResponse{ok,token,expiresIn,account{id,type,value}} 字段齐全" || no "AuthResponse 结构不符"
fi

# 3) 首读（ProfileEnvelope { ok, exists, data }）
GET1=$(curl -s "$BASE/v1/profile" -H "Authorization: Bearer $TOKEN")
echo "$GET1" | python3 -c "
import sys,json
d=json.load(sys.stdin)
assert d['ok'] is True and d['exists'] is False and d['data']=={}
" && ok "首次登录 exists=false, data={}（Unity 端不会误用空档案）" || no "首读结构不符: $GET1"

# 4) 写入：字段与 PlayerProfile 一模一样（含 long 与 float）
PUT=$(curl -s -X PUT "$BASE/v1/profile" -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" --data '{"data":{"version":1,"displayName":"unity@test.local","fov":72.0,"masterVolume":0.8,"bestExtract":3,"totalPlaySeconds":3600,"lastServer":"127.0.0.1:7777","updatedAt":"2026-12-13T15:00:00Z"}}')
echo "$PUT" | python3 -c "import sys,json;d=json.load(sys.stdin);assert d['ok'] and d['bytes']>0" \
  && ok "ProfilePutRequest{data:{...}} 被接受" || no "写入失败: $PUT"

# 5) 回读：8 个字段逐项比对
GET2=$(curl -s "$BASE/v1/profile" -H "Authorization: Bearer $TOKEN")
echo "$GET2" | python3 -c "
import sys,json
d=json.load(sys.stdin)['data']
want={'version':1,'displayName':'unity@test.local','fov':72.0,'masterVolume':0.8,
      'bestExtract':3,'totalPlaySeconds':3600,'lastServer':'127.0.0.1:7777',
      'updatedAt':'2026-12-13T15:00:00Z'}
bad=[k for k,v in want.items() if d.get(k)!=v]
assert not bad, bad
assert isinstance(d['totalPlaySeconds'], int)
" && ok "8 字段回读一致（long 未被转成浮点/字符串）" || no "回读不一致: $GET2"

# 6) 错误体：ErrorResponse { detail: string }
ERR=$(curl -s -X POST "$BASE/v1/auth/email/code" -H "Content-Type: application/json" --data '{"email":"nobody@test.local"}')
echo "$ERR" | python3 -c "
import sys,json
d=json.load(sys.stdin)
assert isinstance(d['detail'], str) and d['detail']
" && ok "ErrorResponse.detail 是字符串（JsonUtility 可解析）" || no "错误体结构不符: $ERR"

echo "PASS=$PASS FAIL=$FAIL"
[ "$FAIL" -eq 0 ]
