"""One-off for 0.3.0: add the weapon rack's, armor rack's and camp spit's words to every Translations/<Language>/guildymcwarface.json
(after gmw_pennants_desc, the file's order kept) and replace the rack's old "for show" description. Machine translations,
as the rest of these files are (README says so). Run: python -X utf8 -I tools/add_strings_030.py [--check]
"""
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
KEYS = ["rack_desc", "rack_hover_aim", "rack_hover_take", "rack_hover_hang", "rack_hover_hotbar", "rack_slot_weapon", "rack_slot_shield",
        "rack_msg_no_weapon", "rack_msg_no_shield", "rack_msg_cant_hang", "rack_msg_taken", "rack_msg_empty", "rack_msg_too_far",
        "rack_msg_refused", "rack_msg_gone", "rack_msg_no_answer", "armorrack_name", "armorrack_desc", "campspit_name", "campspit_desc"]

T = {
    "English": [
        "Weapons and shields hang here, ready to hand, and stay while you are away.", "Look at a slot", "Take down", "Hang what you hold",
        "Hang an item from the hotbar", "Empty weapon slot", "Empty shield slot", "Hold the weapon you want to hang.",
        "Hold the shield you want to hang.", "That cannot hang in this slot.", "Something already hangs there.", "That slot is already empty.",
        "Stand closer to the rack.", "The rack did not take it.", "The rack is not there any more.",
        "The server did not answer: the item is back in your bag.", "Armor Rack", "A stand for a full set of armor and a weapon, set up in camp.",
        "Camp Spit", "A spit over a pan of embers that burns its own wood. It cooks under a tent's roof, where an open fire would choke."],
    "German": [
        "Waffen und Schilde hängen hier griffbereit und bleiben, während du fort bist.", "Schau auf einen Platz", "Abnehmen",
        "Aufhängen, was du hältst", "Gegenstand aus der Schnellleiste aufhängen", "Freier Waffenplatz", "Freier Schildplatz",
        "Halte die Waffe, die du aufhängen willst.", "Halte den Schild, den du aufhängen willst.", "Das passt nicht an diesen Platz.",
        "Dort hängt schon etwas.", "Dieser Platz ist schon leer.", "Geh näher an den Ständer.", "Der Ständer hat es nicht angenommen.",
        "Der Ständer ist nicht mehr da.", "Der Server hat nicht geantwortet: Der Gegenstand ist wieder in deinem Beutel.", "Rüstungsständer",
        "Ein Ständer für eine ganze Rüstung und eine Waffe, im Lager aufgestellt.", "Lagerspieß",
        "Ein Spieß über einer Glutpfanne, der sein eigenes Holz verbrennt. Er gart unter einem Zeltdach, wo ein offenes Feuer ersticken würde."],
    "French": [
        "Armes et boucliers y sont suspendus, à portée de main, et y restent en votre absence.", "Regardez un emplacement", "Décrocher",
        "Suspendre ce que vous tenez", "Suspendre un objet de la barre rapide", "Emplacement d'arme libre", "Emplacement de bouclier libre",
        "Tenez l'arme que vous voulez suspendre.", "Tenez le bouclier que vous voulez suspendre.", "Cela ne peut pas aller à cet emplacement.",
        "Quelque chose y est déjà suspendu.", "Cet emplacement est déjà vide.", "Approchez-vous du râtelier.", "Le râtelier ne l'a pas pris.",
        "Le râtelier n'est plus là.", "Le serveur n'a pas répondu : l'objet est de retour dans votre sac.", "Support d'armure",
        "Un support pour une armure complète et une arme, monté au camp.", "Broche de camp",
        "Une broche au-dessus d'un bac de braises qui brûle son propre bois. Elle cuit sous le toit d'une tente, où un feu ouvert s'étoufferait."],
    "Spanish": [
        "Aquí cuelgan armas y escudos, a mano, y se quedan mientras estás fuera.", "Mira un hueco", "Descolgar", "Colgar lo que sostienes",
        "Colgar un objeto de la barra rápida", "Hueco de arma libre", "Hueco de escudo libre", "Sostén el arma que quieres colgar.",
        "Sostén el escudo que quieres colgar.", "Eso no se puede colgar en este hueco.", "Ya hay algo colgado ahí.", "Ese hueco ya está vacío.",
        "Acércate más al armero.", "El armero no lo aceptó.", "El armero ya no está.", "El servidor no respondió: el objeto ha vuelto a tu bolsa.",
        "Soporte de armadura", "Un soporte para una armadura completa y un arma, montado en el campamento.", "Asador de campamento",
        "Un asador sobre una bandeja de brasas que quema su propia leña. Cocina bajo el techo de una tienda, donde un fuego abierto se ahogaría."],
    "Portuguese_Brazilian": [
        "Armas e escudos ficam pendurados aqui, à mão, e ficam enquanto você está fora.", "Olhe para um espaço", "Retirar",
        "Pendurar o que você segura", "Pendurar um item da barra rápida", "Espaço de arma vazio", "Espaço de escudo vazio",
        "Segure a arma que você quer pendurar.", "Segure o escudo que você quer pendurar.", "Isso não pode ficar neste espaço.",
        "Já há algo pendurado aí.", "Esse espaço já está vazio.", "Chegue mais perto do suporte.", "O suporte não aceitou.",
        "O suporte não está mais lá.", "O servidor não respondeu: o item voltou para a sua bolsa.", "Suporte de armadura",
        "Um suporte para uma armadura completa e uma arma, montado no acampamento.", "Espeto de acampamento",
        "Um espeto sobre uma bandeja de brasas que queima a própria lenha. Cozinha sob o teto de uma barraca, onde uma fogueira aberta sufocaria."],
    "Russian": [
        "Здесь висят оружие и щиты, под рукой, и остаются, пока вас нет.", "Посмотрите на место", "Снять", "Повесить то, что в руках",
        "Повесить предмет с панели быстрого доступа", "Свободное место для оружия", "Свободное место для щита",
        "Возьмите в руки оружие, которое хотите повесить.", "Возьмите в руки щит, который хотите повесить.", "Это нельзя повесить на это место.",
        "Там уже что-то висит.", "Это место уже пусто.", "Подойдите ближе к стойке.", "Стойка не приняла это.", "Стойки больше нет.",
        "Сервер не ответил: предмет вернулся в вашу сумку.", "Стойка для доспехов", "Стойка для полного комплекта доспехов и оружия, поставленная в лагере.",
        "Походный вертел", "Вертел над жаровней, который сжигает свои дрова. Готовит под крышей шатра, где открытый огонь задохнулся бы."],
    "Polish": [
        "Broń i tarcze wiszą tu pod ręką i zostają, gdy cię nie ma.", "Spójrz na miejsce", "Zdejmij", "Powieś to, co trzymasz",
        "Powieś przedmiot z paska skrótów", "Wolne miejsce na broń", "Wolne miejsce na tarczę", "Trzymaj broń, którą chcesz powiesić.",
        "Trzymaj tarczę, którą chcesz powiesić.", "Tego nie da się powiesić w tym miejscu.", "Coś już tam wisi.", "To miejsce jest już puste.",
        "Podejdź bliżej stojaka.", "Stojak tego nie przyjął.", "Stojaka już nie ma.", "Serwer nie odpowiedział: przedmiot wrócił do twojej torby.",
        "Stojak na zbroję", "Stojak na pełną zbroję i broń, ustawiony w obozie.", "Obozowy rożen",
        "Rożen nad misą żaru, który spala własne drewno. Piecze pod dachem namiotu, gdzie otwarty ogień by się udusił."],
    "Chinese": [
        "武器和盾牌挂在这里，触手可及，你不在时也会留着。", "看向一个位置", "取下", "挂上手中的物品", "从快捷栏挂上物品", "空的武器位", "空的盾牌位",
        "请手持要挂上的武器。", "请手持要挂上的盾牌。", "这个位置挂不了它。", "那里已经挂着东西了。", "那个位置已经空了。", "请靠近武器架。",
        "武器架没有接受。", "武器架已经不在了。", "服务器没有回应：物品已回到你的背包。", "盔甲架", "营地里的架子，可放一整套盔甲和一件武器。",
        "营地烤架", "架在炭盆上的烤叉，自己烧木柴。能在帐篷顶下烹饪，而明火在那里会被闷熄。"],
    "Korean": [
        "무기와 방패를 손 닿는 곳에 걸어 두며, 자리를 비워도 그대로 남습니다.", "자리를 바라보세요", "내리기", "들고 있는 것을 걸기",
        "단축바의 아이템 걸기", "빈 무기 자리", "빈 방패 자리", "걸고 싶은 무기를 손에 드세요.", "걸고 싶은 방패를 손에 드세요.",
        "그것은 이 자리에 걸 수 없습니다.", "이미 무언가 걸려 있습니다.", "그 자리는 이미 비어 있습니다.", "거치대에 더 가까이 서세요.",
        "거치대가 받지 않았습니다.", "거치대가 더 이상 없습니다.", "서버가 응답하지 않았습니다: 아이템이 가방으로 돌아왔습니다.", "갑옷 거치대",
        "야영지에 세운, 갑옷 한 벌과 무기 하나를 두는 거치대.", "야영 꼬치구이대",
        "숯불 받침 위의 꼬치로, 제 장작을 태웁니다. 열린 불이 질식할 천막 지붕 아래에서도 요리합니다."],
    "Japanese": [
        "武器と盾をすぐ手の届く所に掛けておけ、留守の間もそのまま残る。", "スロットを見る", "取り外す", "手に持っている物を掛ける",
        "ホットバーのアイテムを掛ける", "空の武器スロット", "空の盾スロット", "掛けたい武器を手に持ってください。", "掛けたい盾を手に持ってください。",
        "それはこのスロットに掛けられません。", "そこには既に何かが掛かっています。", "そのスロットは既に空です。", "ラックにもっと近づいてください。",
        "ラックが受け取りませんでした。", "ラックはもうありません。", "サーバーが応答しませんでした：アイテムはバッグに戻りました。", "鎧掛け",
        "野営地に立てた、鎧一式と武器一つを掛ける台。", "野営の焼き串台",
        "炭火皿の上の焼き串で、自前の薪を燃やす。焚き火なら息が詰まるテントの屋根の下でも調理できる。"],
}


def main():
    check = "--check" in sys.argv
    for lang, words in T.items():
        assert len(words) == len(KEYS), (lang, len(words))
        p = ROOT / "Translations" / lang / "guildymcwarface.json"
        raw = p.read_text(encoding="utf-8")
        old = json.loads(raw)
        if json.dumps(old, ensure_ascii=False, indent=2) + "\n" != raw:
            print(f"{lang}: the file is not in the form this script writes; refusing to rewrite it"); return 2
        new = {}
        for k, v in old.items():
            if k.startswith("gmw_") and k[4:] in KEYS:
                continue
            new[k] = v
            if k == "gmw_rack_name":
                new["gmw_rack_desc"] = words[0]
            if k == "gmw_pennants_desc":
                for key, word in zip(KEYS[1:], words[1:]):
                    new["gmw_" + key] = word
        out = json.dumps(new, ensure_ascii=False, indent=2) + "\n"
        print(f"{lang}: {len(old)} -> {len(new)} keys")
        if not check:
            p.write_text(out, encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
