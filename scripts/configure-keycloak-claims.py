"""Run from repo root: python scripts/configure-keycloak-claims.py.
Updates only the canonical realm and regenerates its Kubernetes ConfigMap.
The original uploaded realm files differed only in Swagger redirect URLs.
Does NOT modify a live realm or provision credentials.
"""
import json
from pathlib import Path

root = Path(__file__).resolve().parents[1]
realm_file = root / "UserService/keycloak/Library-realm.json"
configmap_file = root / "kubernetes/library-keycloak/configmap.yaml"
realm = json.loads(realm_file.read_text(encoding="utf-8-sig"))
assert realm["realm"] == "Library"
realm["accessTokenLifespan"] = 300

profile_provider = realm["components"]["org.keycloak.userprofile.UserProfileProvider"][0]
profile = json.loads(profile_provider["config"]["kc.user.profile.config"][0])
attribute = {
    "name": "library_user_id",
    "displayName": "Library User ID",
    "validations": {"pattern": {"pattern": "^[1-9][0-9]{0,9}$"}},
    "permissions": {"view": ["admin"], "edit": ["admin"]},
    "multivalued": False,
}
profile["attributes"] = [a for a in profile["attributes"] if a["name"] != attribute["name"]]
profile["attributes"].append(attribute)
profile_provider["config"]["kc.user.profile.config"][0] = json.dumps(profile, separators=(",", ":"), ensure_ascii=False)

mappers = [
    {
        "name": "library-api-audience",
        "protocol": "openid-connect",
        "protocolMapper": "oidc-audience-mapper",
        "consentRequired": False,
        "config": {
            "included.custom.audience": "library-api",
            "access.token.claim": "true", "id.token.claim": "false",
            "lightweight.claim": "false",
        },
    },
    {
        "name": "library-user-id-mapper",
        "protocol": "openid-connect",
        "protocolMapper": "oidc-usermodel-attribute-mapper",
        "consentRequired": False,
        "config": {
            "user.attribute": "library_user_id", "claim.name": "library_user_id",
            "jsonType.label": "int", "multivalued": "false",
            "access.token.claim": "true", "id.token.claim": "false",
            "userinfo.token.claim": "false", "lightweight.claim": "false",
        },
    },
]

def add_mappers(client):
    names = {mapper["name"] for mapper in mappers}
    client["protocolMappers"] = [m for m in client.get("protocolMappers", []) if m["name"] not in names] + mappers

swagger = next(c for c in realm["clients"] if c["clientId"] == "library-userservice")
add_mappers(swagger)
for key, value in [("redirectUris", "http://localhost:18084/swagger/oauth2-redirect.html"),
                   ("webOrigins", "http://localhost:18084")]:
    if value not in swagger[key]:
        swagger[key].append(value)

frontend = next((c for c in realm["clients"] if c["clientId"] == "library-frontend"), None)
if frontend is None:
    frontend = {
        "clientId": "library-frontend", "name": "Library Frontend",
        "enabled": True, "protocol": "openid-connect", "publicClient": True,
        "standardFlowEnabled": True, "implicitFlowEnabled": False,
        "directAccessGrantsEnabled": False, "serviceAccountsEnabled": False,
        "redirectUris": ["http://localhost:5173/*"],
        "webOrigins": ["http://localhost:5173"],
        "attributes": {"pkce.code.challenge.method": "S256", "post.logout.redirect.uris": "http://localhost:5173/*"},
        "defaultClientScopes": ["web-origins", "acr", "profile", "roles", "basic", "email"],
        "optionalClientScopes": [],
    }
    realm["clients"].append(frontend)
add_mappers(frontend)

text = json.dumps(realm, indent=2, ensure_ascii=False) + "\n"
realm_file.write_text(text, encoding="utf-8")
header = "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: library-keycloak-realm\n  namespace: library\ndata:\n  Library-realm.json: |\n"
configmap_file.write_text(header + "".join("    " + line + "\n" for line in text.splitlines()), encoding="utf-8")
print("Realm files updated. Existing Keycloak realms still need the live changes described in the guide.")
