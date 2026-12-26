#!/usr/bin/env python3
"""Adds the 0.4.0 strings (two-sides mode) to src/GmwLocalization.cs (English) and to the ten translation files. Run once; a second run changes nothing.
  python -X utf8 -I tools/add_strings_040.py
The nine languages are machine translations, like the rest of this mod's (the README says so)."""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
KEYS = ["gmw_side_name", "gmw_side_join", "gmw_side_home", "gmw_side_other", "gmw_side_closed", "gmw_side_noguild",
        "gmw_side_msg_not_ready", "gmw_side_msg_joined", "gmw_side_msg_season", "gmw_outpost_shield_closed",
        "gmw_side_sign_join", "gmw_side_sign_closed", "gmw_side_sign_home", "gmw_side_sign_other", "gmw_side_sign_shut"]
WORDS = {
    "English": ["Portal of $1", "Walk through to join $1.", "Walk through to go home.", "You belong to $1. This portal is not yours.",
                "$1 has too many players just now. Take the other portal, or come back later.",
                "This realm has two sides. Walk through one of the two portals to join one.",
                "The portal does not answer yet. Tell an admin.", "You belong to $1 now.", "A new season has begun. Choose your side.", "Shielded: too few players of one side are on",
        "Join the $1 side", "Closed until $1 catches up", "Way home", "Not your side", "Not open yet"],
    "German": ["Portal von $1", "Geh hindurch, um dich $1 anzuschließen.", "Geh hindurch, um nach Hause zu kommen.", "Du gehörst zu $1. Dieses Portal ist nicht deines.",
               "$1 hat gerade zu viele Spieler. Nimm das andere Portal oder komm später wieder.",
               "Dieses Reich hat zwei Seiten. Geh durch eines der beiden Portale, um dich einer anzuschließen.",
               "Das Portal antwortet noch nicht. Sag einem Admin Bescheid.", "Du gehörst jetzt zu $1.", "Eine neue Saison hat begonnen. Wähle deine Seite.", "Geschützt: Von einer Seite sind zu wenige Spieler da",
        "Schließ dich $1 an", "Geschlossen, bis $1 aufholt", "Heimweg", "Nicht deine Seite", "Noch nicht offen"],
    "French": ["Portail de $1", "Traversez pour rejoindre $1.", "Traversez pour rentrer chez vous.", "Vous appartenez à $1. Ce portail n'est pas le vôtre.",
               "$1 a trop de joueurs pour le moment. Prenez l'autre portail ou revenez plus tard.",
               "Ce royaume a deux camps. Traversez l'un des deux portails pour en rejoindre un.",
               "Le portail ne répond pas encore. Prévenez un admin.", "Vous appartenez maintenant à $1.", "Une nouvelle saison a commencé. Choisissez votre camp.", "Protégé : trop peu de joueurs d'un camp sont connectés",
        "Rejoindre $1", "Fermé en attendant $1", "Vers chez vous", "Pas votre camp", "Pas encore ouvert"],
    "Spanish": ["Portal de $1", "Crúzalo para unirte a $1.", "Crúzalo para volver a casa.", "Perteneces a $1. Este portal no es el tuyo.",
                "$1 tiene demasiados jugadores ahora mismo. Usa el otro portal o vuelve más tarde.",
                "Este reino tiene dos bandos. Cruza uno de los dos portales para unirte a uno.",
                "El portal aún no responde. Avisa a un administrador.", "Ahora perteneces a $1.", "Ha empezado una nueva temporada. Elige tu bando.", "Protegido: hay muy pocos jugadores conectados de uno de los bandos",
        "Únete a $1", "Cerrado hasta que $1 iguale", "Camino a casa", "No es tu bando", "Aún no está abierto"],
    "Portuguese_Brazilian": ["Portal de $1", "Atravesse para se juntar a $1.", "Atravesse para ir para casa.", "Você pertence a $1. Este portal não é o seu.",
                             "$1 tem jogadores demais agora. Use o outro portal ou volte mais tarde.",
                             "Este reino tem dois lados. Atravesse um dos dois portais para se juntar a um deles.",
                             "O portal ainda não responde. Avise um administrador.", "Agora você pertence a $1.", "Uma nova temporada começou. Escolha o seu lado.", "Protegido: há poucos jogadores online de um dos lados",
        "Junte-se a $1", "Fechado até $1 alcançar", "Caminho de casa", "Não é o seu lado", "Ainda não abriu"],
    "Russian": ["Портал: $1", "Пройдите, чтобы вступить в $1.", "Пройдите, чтобы попасть домой.", "Ваша сторона: $1. Этот портал не ваш.",
                "Сейчас слишком много игроков: $1. Идите в другой портал или вернитесь позже.",
                "В этом мире две стороны. Пройдите через один из двух порталов, чтобы вступить в одну из них.",
                "Портал пока не отвечает. Сообщите администратору.", "Теперь ваша сторона: $1.", "Начался новый сезон. Выберите сторону.", "Под щитом: в сети слишком мало игроков одной из сторон",
        "Вступить: $1", "Закрыто, пока не догонит: $1", "Путь домой", "Не ваша сторона", "Пока закрыто"],
    "Polish": ["Portal: $1", "Przejdź, aby dołączyć do $1.", "Przejdź, aby wrócić do domu.", "Należysz do $1. Ten portal nie jest twój.",
               "$1 ma teraz zbyt wielu graczy. Wybierz drugi portal albo wróć później.",
               "Ta kraina ma dwie strony. Przejdź przez jeden z dwóch portali, aby dołączyć do jednej z nich.",
               "Portal jeszcze nie odpowiada. Powiadom administratora.", "Należysz teraz do $1.", "Zaczął się nowy sezon. Wybierz swoją stronę.", "Osłonięty: zbyt mało graczy jednej ze stron jest w grze",
        "Dołącz: $1", "Zamknięte, aż $1 nadrobi", "Droga do domu", "Nie twoja strona", "Jeszcze zamknięte"],
    "Chinese": ["$1的传送门", "穿过它即可加入$1。", "穿过它即可回家。", "你属于$1。这不是你的传送门。",
                "$1现在的玩家太多了。请走另一扇传送门，或稍后再来。",
                "这个世界分为两方。穿过两扇传送门中的一扇即可加入其中一方。",
                "传送门还没有回应。请告诉管理员。", "你现在属于$1。", "新赛季开始了。选择你的阵营。", "受保护：其中一方在线的玩家太少",
        "加入$1", "暂时关闭，等待$1追上", "回家之路", "不是你的阵营", "尚未开放"],
    "Korean": ["$1의 차원문", "통과하면 $1에 합류합니다.", "통과하면 집으로 돌아갑니다.", "당신은 $1 소속입니다. 이 차원문은 당신의 것이 아닙니다.",
               "지금 $1에 플레이어가 너무 많습니다. 다른 차원문을 이용하거나 나중에 다시 오세요.",
               "이 세계에는 두 진영이 있습니다. 두 차원문 중 하나를 통과하면 합류합니다.",
               "차원문이 아직 응답하지 않습니다. 관리자에게 알려 주세요.", "이제 당신은 $1 소속입니다.", "새 시즌이 시작되었습니다. 진영을 선택하세요.", "보호됨: 한쪽 진영의 접속자가 너무 적음",
        "$1 진영에 합류", "$1이(가) 따라올 때까지 닫힘", "집으로 가는 길", "당신의 진영이 아님", "아직 열리지 않음"],
    "Japanese": ["$1のポータル", "通り抜けると$1に加わります。", "通り抜けると拠点に戻ります。", "あなたは$1の一員です。このポータルは使えません。",
                 "$1は今、人数が多すぎます。もう一方のポータルを使うか、後でまた来てください。",
                 "この世界には二つの陣営があります。二つのポータルのどちらかを通り抜けて加わってください。",
                 "ポータルはまだ応答しません。管理者に知らせてください。", "あなたは$1の一員になりました。", "新しいシーズンが始まりました。陣営を選んでください。", "保護中: 片方の陣営の参加者が少なすぎます",
        "$1に加わる", "$1が追いつくまで閉鎖中", "拠点への帰り道", "あなたの陣営ではない", "まだ開いていない"],
}

for lang, words in WORDS.items():
    assert len(words) == len(KEYS), lang
    p = ROOT / "Translations" / lang / "guildymcwarface.json"
    data = json.loads(p.read_text(encoding="utf-8"))
    data.update(dict(zip(KEYS, words)))
    p.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

src = ROOT / "src" / "GmwLocalization.cs"
text = src.read_text(encoding="utf-8")
if "gmw_side_name" not in text:
    mark = "            // patterns (ClothPatterns.Ids"
    block = "            // 0.4.0: two-sides mode, the two portals (src/Sides/SidesClient.cs)\n"
    block += "".join('            { "%s", %s },\n' % (k, json.dumps(w, ensure_ascii=False)) for k, w in zip(KEYS, WORDS["English"])) + "\n"
    assert text.count(mark) == 1
    src.write_text(text.replace(mark, block + mark), encoding="utf-8", newline="\n")
print("0.4.0 strings:", len(KEYS), "keys in", len(WORDS), "languages")
