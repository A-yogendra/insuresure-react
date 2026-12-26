import json, os, sys, urllib.request, urllib.error, uuid
# End-to-end check of every role through the HTTP API. Needs the API running on :5080 and the seed
# passwords in the environment: CUST (customers), OFF (officers), ADM (admin).
# Usage:  CUST=... OFF=... ADM=... python tools/smoke_test.py
B = "http://localhost:5080/api"

def call(method, path, body=None, token=None, raw=False, files=None):
    headers = {}
    data = None
    if token: headers["Authorization"] = "Bearer " + token
    if files:
        boundary = uuid.uuid4().hex
        parts = []
        for k, v in (body or {}).items():
            parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode())
        for k, (fname, content, ctype) in files.items():
            parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"; filename="{fname}"\r\nContent-Type: {ctype}\r\n\r\n'.encode() + content + b"\r\n")
        parts.append(f"--{boundary}--\r\n".encode())
        data = b"".join(parts)
        headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
    elif body is not None:
        data = json.dumps(body).encode(); headers["Content-Type"] = "application/json"
    req = urllib.request.Request(B + path, data=data, method=method, headers=headers)
    try:
        with urllib.request.urlopen(req) as r:
            payload = r.read()
            return r.status, (payload if raw else (json.loads(payload) if payload else None))
    except urllib.error.HTTPError as e:
        payload = e.read()
        try: return e.code, json.loads(payload)
        except Exception: return e.code, payload.decode(errors="ignore")

ok = 0; bad = 0
def check(name, cond, detail=""):
    global ok, bad
    if cond: ok += 1; print("  ok  ", name)
    else: bad += 1; print("  FAIL", name, detail)

pw = {k: os.environ[k] for k in ("CUST", "OFF", "ADM")}
print("auth")
s, r = call("POST", "/auth/login", {"email": "ravi@insuresure.test", "password": "wrong-password"}); check("wrong password -> 400", s == 400, s)
s, r = call("POST", "/auth/login", {"email": "ravi@insuresure.test", "password": pw["CUST"]}); check("ravi login", s == 200 and r["user"]["role"] == "Customer", s); ravi = r["token"]
s, r = call("GET", "/claims"); check("claims need a token -> 401", s == 401, s)
s, r = call("GET", "/auth/me", token=ravi); check("me", s == 200 and r["email"] == "ravi@insuresure.test")

print("customer")
s, d = call("GET", "/dashboard/customer", token=ravi); check("customer dashboard", s == 200 and d["name"], s)
s, plans = call("GET", "/plans"); check("plans public", s == 200 and len(plans) == 4, s)
s, claims = call("GET", "/claims", token=ravi); check("ravi claims", s == 200 and len(claims) >= 1, s)
cid = [c for c in claims if c["number"]][0]["id"]
s, det = call("GET", f"/claims/{cid}", token=ravi); check("claim details", s == 200 and len(det["billItems"]) == 6, (s, det if s != 200 else len(det["billItems"])))
s, chk = call("POST", f"/claims/{cid}/check", token=ravi); check("check readiness = 55", s == 200 and chk["score"] == 55, chk)
s, rep = call("GET", f"/claims/{cid}/report", token=ravi); check("report insurer pays 91125", s == 200 and rep["insurerPays"] == 91125, rep.get("insurerPays") if s == 200 else rep)
s, pdf = call("GET", f"/claims/{cid}/report.pdf", token=ravi, raw=True); check("report pdf", s == 200 and pdf[:4] == b"%PDF", s)
docs = [d for row in det["checklist"] for d in row["uploaded"]]
s, f = call("GET", f"/documents/{docs[0]['id']}", token=ravi, raw=True); check("open own document", s == 200 and len(f) > 100, s)
s, r = call("POST", f"/claims/{cid}/bill-items", {"categoryId": det["billItems"][0]["categoryId"], "description": "Second ward line", "billDate": det["billItems"][0]["billDate"], "days": 1, "ratePerDay": 1000, "billedAmount": 1000}, token=ravi)
check("second ward line rejected", s == 400 and "already has" in r["title"], r)
s, r = call("POST", f"/claims/{cid}/documents", {"docTypeId": det["checklist"][0]["docTypeId"]}, token=ravi, files={"file": ("evil.exe", b"MZ\x90\x00" + b"x" * 200, "application/octet-stream")})
check("upload .exe rejected", s == 400, (s, r))

print("register + buy")
email = f"test{uuid.uuid4().hex[:6]}@example.com"
s, r = call("POST", "/auth/register", {"fullName": "Test User", "email": email, "password": "Passw0rd!x", "dateOfBirth": "1995-04-12", "gender": "Female", "phone": None, "addressLine": None, "city": "Hyderabad"})
check("register", s == 200 and r["user"]["role"] == "Customer", r); nu = r["token"]
plan = plans[1]
members = [{"fullName": "Test User", "dateOfBirth": "1995-04-12", "gender": "Female", "relationship": "Self", "diseaseIds": []}]
s, q = call("POST", "/policies/quote", {"planId": plan["id"], "sumInsured": plan["sumInsuredOptions"][0], "members": members}, token=nu); check("quote", s == 200 and q["isValid"] and q["annualPremium"] > 0, q)
s, pol = call("POST", "/policies", {"planId": plan["id"], "sumInsured": plan["sumInsuredOptions"][0], "members": members}, token=nu); check("buy -> pending", s == 201 and pol["awaitingPayment"], pol)
s, paid = call("POST", f"/policies/{pol['id']}/pay", {"mode": "UPI"}, token=nu); check("pay -> active", s == 200 and paid["status"] == "Active", paid)
s, r = call("GET", f"/claims/{cid}", token=nu); check("other customer's claim -> 404", s == 404, s)
s, r = call("GET", f"/documents/{docs[0]['id']}", token=nu, raw=True); check("other customer's document -> 404", s == 404, s)

print("officer")
s, r = call("POST", "/auth/login", {"email": "officer1@insuresure.test", "password": pw["OFF"]}); off = r["token"]
s, r = call("GET", "/claims", token=off); check("officer cannot use customer API -> 403", s == 403, s)
s, od = call("GET", "/dashboard/officer", token=off); check("officer dashboard", s == 200 and od["submitted"] + od["underReview"] > 0, s)
s, queue = call("GET", "/officer/queue", token=off); check("queue", s == 200 and len(queue) > 0, s)
qid = queue[0]["id"]
s, oc = call("GET", f"/officer/claims/{qid}", token=off); check("open claim -> UnderReview", s == 200 and oc["summary"]["status"] == "UnderReview", (s, oc if s != 200 else oc["summary"]["status"]))
s, r = call("POST", f"/officer/claims/{qid}/decision", {"decision": "Approved", "approvedAmount": 0, "remarks": "bad"}, token=off); check("invalid decision -> 400", s == 400, r)
amt = oc["suggestedAmount"] or 1000
s, r = call("POST", f"/officer/claims/{qid}/decision", {"decision": "Approved", "approvedAmount": amt, "remarks": "All documents verified."}, token=off)
check("approve", s == 200 and r["summary"]["status"] == "Approved", r if s != 200 else r["summary"]["status"])

print("admin")
s, r = call("POST", "/auth/login", {"email": "admin@insuresure.test", "password": pw["ADM"]}); adm = r["token"]
s, r = call("GET", "/admin/tables", token=off); check("officer cannot use admin -> 403", s == 403, s)
s, tables = call("GET", "/admin/tables", token=adm); check("11 tables", s == 200 and len(tables) == 11, s)
s, pg = call("GET", "/admin/tables/hospitals?q=Hyderabad", token=adm); check("hospitals search", s == 200 and pg["total"] > 0, s)
s, row = call("POST", "/admin/tables/hospitals", {"Name": "Smoke Test Hospital", "City": "Pune", "IsNetwork": True, "StandardRoomRate": "4500"}, token=adm); check("create hospital", s == 200 and row["display"]["Name"] == "Smoke Test Hospital", row)
s, row2 = call("PUT", f"/admin/tables/hospitals/{row['key']}", {"Name": "Smoke Test Hospital 2", "City": "Pune", "IsNetwork": False, "StandardRoomRate": "5000"}, token=adm); check("update hospital", s == 200 and row2["values"]["IsNetwork"] is False, row2)
s, r = call("POST", "/admin/tables/hospitals", {"Name": "", "City": "Pune", "IsNetwork": True, "StandardRoomRate": "x"}, token=adm); check("invalid hospital -> 400", s == 400, r)
s, r = call("DELETE", f"/admin/tables/hospitals/{row['key']}", token=adm); check("delete hospital", s == 204, s)
s, r = call("DELETE", "/admin/tables/rule-settings/MaxFileSizeMB", token=adm); check("engine setting protected", s == 400, r)
s, r = call("PUT", "/admin/tables/rule-settings/MissingDocPenalty", {"SettingValue": "5", "DataType": "Int"}, token=adm); check("positive penalty rejected", s == 400, r)
s, audit = call("GET", "/admin/audit", token=adm); check("audit has the changes", s == 200 and any(a["entity"] == "Hospital" for a in audit), s)
s, ad = call("GET", "/dashboard/admin", token=adm); check("admin dashboard", s == 200 and ad["counts"]["Claims"] > 0, s)

print(f"\n{ok} passed, {bad} failed")
sys.exit(1 if bad else 0)
