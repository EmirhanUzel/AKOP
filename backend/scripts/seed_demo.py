#!/usr/bin/env python3
"""AKOP demo verisi: Ankara'daki kurumlar, birimleri ve her kurum için bir OrgManager hesabı.

Servisler (Identity 5101, Institution 5102) çalışırken API üzerinden yazar; veritabanına doğrudan dokunmaz.
Tekrar çalıştırılabilir: var olan kurum, hesap ve birim atlanır.

Kullanım:
    AKOP_ADMIN_EMAIL=... AKOP_ADMIN_PASSWORD=... AKOP_DEMO_PASSWORD=... python3 backend/scripts/seed_demo.py

    AKOP_ADMIN_*      : SystemAdmin hesabı (kurum ve kurum kullanıcısı oluşturmak için)
    AKOP_DEMO_PASSWORD: oluşturulacak OrgManager hesaplarının ortak parolası (en az 8 karakter,
                        büyük/küçük harf, rakam ve sembol). Parola repoya yazılmaz.
"""

import json
import os
import sys
import unicodedata
import urllib.error
import urllib.request

IDENTITY = os.environ.get("AKOP_IDENTITY_URL", "http://localhost:5101")
INSTITUTION = os.environ.get("AKOP_INSTITUTION_URL", "http://localhost:5102")

ORGANIZATION_TYPE = "Belediye"

# Plan A7. District None: il geneli kurum (ilçe belediyelerinin olduğu her ilçeden de sorumlu)
ORGANIZATIONS = [
    {
        "name": "Çankaya Belediyesi",
        "city": "Ankara",
        "district": "Çankaya",
        "manager": "cankaya.yonetici@akop.test",
        "departments": [
            ("Fen İşleri Müdürlüğü", ["ROAD_DAMAGE", "SIDEWALK"]),
            ("Temizlik İşleri Müdürlüğü", ["WASTE"]),
        ],
    },
    {
        "name": "Ankara Büyükşehir Belediyesi",
        "city": "Ankara",
        "district": None,
        "manager": "buyuksehir.yonetici@akop.test",
        "departments": [
            ("Yol Bakım Dairesi", ["ROAD_DAMAGE"]),
        ],
    },
    {
        "name": "ASKİ",
        "city": "Ankara",
        "district": None,
        "manager": "aski.yonetici@akop.test",
        "departments": [
            ("Şebeke Dairesi", ["WATER_LEAK"]),
        ],
    },
]


def call(method, url, body=None, token=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    data = None if body is None else json.dumps(body).encode()
    request = urllib.request.Request(url, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(request, timeout=15) as response:
            raw = response.read().decode()
            status = response.status
    except urllib.error.HTTPError as error:
        raw = error.read().decode()
        status = error.code
    try:
        return status, json.loads(raw) if raw else None
    except ValueError:
        return status, raw


def login(email, password):
    status, body = call("POST", f"{IDENTITY}/api/Auth/login", {"email": email, "password": password})
    return body["accessToken"] if status == 200 else None


# Kurum adları ve il/ilçe karşılaştırması büyük/küçük harf ve Türkçe karakterden bağımsız
def normalize(value):
    if not value:
        return ""
    value = value.strip().replace("ı", "i").replace("İ", "I")
    value = unicodedata.normalize("NFKD", value)
    return "".join(c for c in value if not unicodedata.combining(c)).upper()


def require_env(name):
    value = os.environ.get(name)
    if not value:
        sys.exit(f"{name} ortam değişkeni gerekli. Kullanım için dosyanın başına bakın.")
    return value


def main():
    admin_email = require_env("AKOP_ADMIN_EMAIL")
    admin_password = require_env("AKOP_ADMIN_PASSWORD")
    demo_password = require_env("AKOP_DEMO_PASSWORD")

    admin = login(admin_email, admin_password)
    if not admin:
        sys.exit("SystemAdmin girişi başarısız. Servisler çalışıyor mu, hesap SystemAdmin mi?")

    status, types = call("GET", f"{INSTITUTION}/api/OrganizationTypes", token=admin)
    if status != 200:
        sys.exit(f"Kurum türleri alınamadı ({status}). Hesap SystemAdmin mi?")

    org_type = next((t for t in types if normalize(t["name"]) == normalize(ORGANIZATION_TYPE)), None)
    if org_type is None:
        status, org_type = call("POST", f"{INSTITUTION}/api/OrganizationTypes", {"name": ORGANIZATION_TYPE}, token=admin)
        if status not in (200, 201):
            sys.exit(f"Kurum türü oluşturulamadı ({status}): {org_type}")
        print(f"+ kurum türü: {ORGANIZATION_TYPE}")

    _, existing = call("GET", f"{INSTITUTION}/api/Organizations", token=admin)
    warnings = []

    for spec in ORGANIZATIONS:
        organization = next(
            (o for o in existing
             if normalize(o["name"]) == normalize(spec["name"]) and normalize(o["city"]) == normalize(spec["city"])),
            None,
        )

        if organization is None:
            status, organization = call("POST", f"{INSTITUTION}/api/Organizations", {
                "name": spec["name"],
                "organizationTypeId": org_type["id"],
                "city": spec["city"],
                "district": spec["district"],
            }, token=admin)
            if status != 201:
                sys.exit(f"{spec['name']} oluşturulamadı ({status}): {organization}")
            print(f"+ kurum: {spec['name']}")
        else:
            print(f"= kurum zaten var: {spec['name']}")
            # Kurum güncelleme ucu yok; ilçe yanlışsa elle düzeltilmeli (docs/backend.md)
            if normalize(organization.get("district")) != normalize(spec["district"]):
                warnings.append(
                    f"{spec['name']} ilçesi '{organization.get('district') or 'boş'}', "
                    f"olması gereken '{spec['district'] or 'boş'}'. Kurum id: {organization['id']}"
                )

        manager = login(spec["manager"], demo_password)
        if manager is None:
            status, body = call("POST", f"{IDENTITY}/api/Users/institution", {
                "email": spec["manager"],
                "password": demo_password,
                "firstName": "Demo",
                "lastName": "Yönetici",
                "institutionId": organization["id"],
                "role": "OrgManager",
            }, token=admin)
            if status != 201:
                warnings.append(f"{spec['manager']} oluşturulamadı ({status}): {body}")
                continue
            print(f"+ OrgManager: {spec['manager']}")
            manager = login(spec["manager"], demo_password)
        else:
            print(f"= OrgManager zaten var: {spec['manager']}")

        for name, codes in spec["departments"]:
            status, body = call("POST", f"{INSTITUTION}/api/Organizations/me/departments",
                                {"name": name, "categoryCodes": codes}, token=manager)
            if status == 201:
                print(f"  + birim: {name} → {', '.join(codes)}")
            elif status == 409:
                print(f"  = birim zaten var: {name}")
            else:
                warnings.append(f"{spec['name']} / {name} birimi oluşturulamadı ({status}): {body}")

    if warnings:
        print("\nUyarılar:")
        for warning in warnings:
            print("  ! " + warning)
        sys.exit(1)

    print("\nDemo verisi hazır.")


if __name__ == "__main__":
    main()
