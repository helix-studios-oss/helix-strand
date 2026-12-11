"""Guide pages of the official Melee module (written to modules/melee/unity)."""
from common import *
from core_nodes import N
from core_topics import T

MELEE_NODES = {
"melee.fighter.attack@1": N(
  ("Makes a fighter attack: wind-up, strike, recovery.", "Hace que un luchador ataque: preparación, golpe, recuperación."),
  [("Enemies that swing when the player is close.", "Enemigos que golpean cuando el jugador está cerca."),
   ("A heavy attack on another button.", "Un ataque fuerte en otro botón.")],
  tips=[("> Player fighters attack with their button without any Event. Leave *attack* empty for the next attack of the combo, or name one.", "> Los luchadores del jugador atacan con su botón sin ningún Event. Dejá *attack* vacío para el siguiente ataque del combo, o poné el nombre de uno."),
        ("> Called during an attack it queues the next one, like pressing the button again.", "> Si se llama durante un ataque, deja el siguiente en cola, como apretar el botón otra vez.")],
  related=["melee.fighter.in-reach@1", "melee.event.on-attack@1", "topic:melee-combat", "demo:arena-trial"],
  examples=[ex(("Enemy that swings when close", "Enemigo que golpea cuando está cerca"), ("On the enemy, with a Strand Melee (Player Controlled off).", "En el enemigo, con un Strand Melee (Player Controlled apagado)."),
     ev(("Fight", "Pelear"), [on_start()],
        [while_(None, [iff([n("melee.fighter.in-reach@1", target=obj("Player"))], [n("melee.fighter.attack@1"), wait(0.6)]), frames()])]))]),
"melee.fighter.block@1": N(
  ("Raises a fighter's guard.", "Levanta la guardia de un luchador."),
  [("Enemies that block after being hit.", "Enemigos que se cubren después de recibir un golpe."),
   ("Bosses that wait behind their shield.", "Jefes que esperan detrás de su escudo.")],
  tips=[("> Hits from the front lose *Block Reduction* percent of their damage. A hit within *Parry Window* seconds of raising the guard is parried: no damage, and the attacker is staggered.", "> Los golpes de frente pierden *Block Reduction* por ciento del daño. Un golpe dentro de *Parry Window* segundos de levantar la guardia se repele: no hace daño y el atacante queda aturdido."),
        ("> With *seconds* 0 the guard stays up until [[melee.fighter.stop-blocking@1|Stop blocking]].", "> Con *seconds* en 0 la guardia queda arriba hasta [[melee.fighter.stop-blocking@1|Stop blocking]].")],
  related=["melee.event.on-block@1", "melee.event.on-parry@1", "demo:arena-trial"],
  examples=[ex(("Guard after a hit", "Cubrirse después de un golpe"), ("On the enemy.", "En el enemigo."),
     ev(("Guard", "Cubrirse"), [n("stats.damage.on-damage@1", kind="melee")], [wait(0.3), n("melee.fighter.block@1", seconds=1.5)]))]),
"melee.fighter.stop-blocking@1": N(
  ("Lowers a fighter's guard.", "Baja la guardia de un luchador."),
  [("Ending a guard raised with Block (seconds 0).", "Terminar una guardia levantada con Block (seconds en 0).")],
  related=["melee.fighter.block@1"]),
"melee.fighter.cancel@1": N(
  ("Stops a fighter's attack at once.", "Corta el ataque de un luchador en el acto."),
  [("Dodging out of an attack; a cutscene starting.", "Esquivar en medio de un ataque; empieza una escena.")],
  related=["melee.fighter.attack@1"]),
"melee.fighter.stagger@1": N(
  ("Staggers a fighter: it cannot attack or block for a while.", "Aturde a un luchador: no puede atacar ni cubrirse por un rato."),
  [("Stuns from explosions, traps and spells.", "Aturdimientos de explosiones, trampas y hechizos.")],
  tips=[("> Hits stagger fighters by themselves (each attack's *Stagger*).", "> Los golpes aturden solos a los luchadores (el *Stagger* de cada ataque).")],
  related=["melee.event.on-stagger@1", "melee.fighter.is-staggered@1"]),
"melee.fighter.set-power@1": N(
  ("Changes how hard a fighter hits.", "Cambia qué tan fuerte pega un luchador."),
  [("Upgrades, a rage mode, power-ups.", "Mejoras, un modo furia, potenciadores.")],
  related=["melee.fighter.attack@1"]),
"melee.fighter.is-attacking@1": N(
  ("True from an attack's wind-up to the end of its recovery.", "Verdadera desde la preparación de un ataque hasta el final de su recuperación."),
  [("No walking while attacking.", "No caminar mientras ataca.")],
  related=["melee.fighter.attack@1"]),
"melee.fighter.is-blocking@1": N(
  ("True while a fighter's guard is up.", "Verdadera mientras un luchador tiene la guardia arriba."),
  [("Enemies that wait while the player blocks.", "Enemigos que esperan mientras el jugador se cubre.")],
  related=["melee.fighter.block@1"]),
"melee.fighter.is-staggered@1": N(
  ("True while a fighter is staggered.", "Verdadera mientras un luchador está aturdido."),
  [("Bonus damage on staggered enemies.", "Daño extra contra enemigos aturdidos.")],
  related=["melee.fighter.stagger@1"]),
"melee.fighter.in-reach@1": N(
  ("True when an object is close enough and in front of a fighter for its next attack to hit it.", "Verdadera cuando un objeto está lo bastante cerca y adelante de un luchador para que su próximo ataque le pegue."),
  [("Enemies that know when to swing.", "Enemigos que saben cuándo golpear.")],
  related=["melee.fighter.attack@1"]),
"melee.fighter.combo@1": N(
  ("The current attack's place in the combo.", "El lugar del ataque actual en el combo."),
  [("Showing the combo step; extra effects on the finisher.", "Mostrar el paso del combo; efectos extra en el remate.")],
  related=["melee.event.on-attack@1"]),
"melee.event.on-attack@1": N(
  ("Fires on a fighter's own Events when an attack starts.", "Se dispara en los Events del propio luchador cuando empieza un ataque."),
  [("Playing the swing animation; a grunt.", "Reproducir la animación del golpe; un quejido.")],
  tips=[("> Args: `attack` (its name), `combo` (its place, from 1). Set *attack* to listen to one attack only.", "> Args: `attack` (su nombre), `combo` (su lugar, desde 1). Poné *attack* para escuchar un solo ataque.")],
  related=["melee.event.on-strike@1"]),
"melee.event.on-strike@1": N(
  ("Fires on a fighter's own Events when an attack's strike begins.", "Se dispara en los Events del propio luchador cuando empieza el golpe de un ataque."),
  [("The swoosh sound, a weapon trail.", "El sonido del golpe en el aire, una estela del arma.")],
  related=["melee.event.on-hit@1"],
  examples=[ex(("Swoosh", "Zumbido"), ("On the fighter, with an Audio Source.", "En el luchador, con un Audio Source."),
     ev(("Swoosh", "Zumbido"), [n("melee.event.on-strike@1")], [n("audio.sound.play@1")]))]),
"melee.event.on-hit@1": N(
  ("Fires on a fighter's own Events for each object one of its attacks hits.", "Se dispara en los Events del propio luchador por cada objeto que golpea uno de sus ataques."),
  [("Hit sparks, a short freeze, points.", "Chispas de impacto, una pausa corta, puntos.")],
  tips=[("> Target is what it hit. Args: `damage`, `attack`, `blocked`, `parried`. The thing hit also gets When it is damaged (kind melee).", "> Target es lo que golpeó. Args: `damage`, `attack`, `blocked`, `parried`. Lo golpeado también recibe When it is damaged (kind melee).")],
  related=["stats.damage.on-damage@1"]),
"melee.event.on-block@1": N(
  ("Fires on a fighter's own Events when its guard stops a hit.", "Se dispara en los Events del propio luchador cuando su guardia frena un golpe."),
  [("The clang; using stamina for each block.", "El ruido metálico; gastar aguante por cada bloqueo.")],
  tips=[("> Target is the attacker. Args: `damage` (what got through), `attack`.", "> Target es el atacante. Args: `damage` (lo que pasó), `attack`.")],
  related=["melee.fighter.block@1", "stats.attribute.change@1"],
  examples=[ex(("Blocking costs stamina", "Cubrirse gasta aguante"), ("On the player, with a stamina attribute in its Strand Stats.", "En el jugador, con un atributo stamina en su Strand Stats."),
     ev(("Tire", "Cansarse"), [n("melee.event.on-block@1")], [n("stats.attribute.change@1", attribute="stamina", amount=-15)]))]),
"melee.event.on-parry@1": N(
  ("Fires on a fighter's own Events when it parries a hit.", "Se dispara en los Events del propio luchador cuando repele un golpe."),
  [("A bright flash and a sound; a counterattack.", "Un destello y un sonido; un contraataque.")],
  tips=[("> Target is the attacker, now staggered for *Parry Stagger* seconds.", "> Target es el atacante, ahora aturdido por *Parry Stagger* segundos.")],
  related=["melee.fighter.block@1", "melee.event.on-stagger@1"]),
"melee.event.on-stagger@1": N(
  ("Fires on a fighter's own Events when it is staggered.", "Se dispara en los Events del propio luchador cuando queda aturdido."),
  [("The hit reaction animation; stars over the head.", "La animación de reacción al golpe; estrellitas sobre la cabeza.")],
  tips=[("> Target is who caused it. Args: `seconds`.", "> Target es quien lo causó. Args: `seconds`.")],
  related=["melee.fighter.is-staggered@1"]),
}

MELEE_TOPICS = [
T("melee-combat", ("Melee combat", "Combate cuerpo a cuerpo"), "swords", 51,
  ("Swords and fists: combos, blocks, parries and staggers.", "Espadas y puños: combos, bloqueos, contraataques y aturdimientos."),
  [("## A fighter for the player", "## Un luchador para el jugador"),
   ("Add **Strand Melee** to the player (with a **Strand Stats** for health). With *Player Controlled* on, the left mouse button attacks and the right one blocks. Pressing again during an attack goes on with the combo.",
    "Agregá **Strand Melee** al jugador (con un **Strand Stats** para la vida). Con *Player Controlled* prendido, el botón izquierdo del mouse ataca y el derecho cubre. Apretar otra vez durante un ataque sigue el combo."),
   ("## Attacks", "## Ataques"),
   ("Each attack has a *Windup* (before the strike, when a hit can interrupt it), an *Active* time (the strike), a *Recovery*, a *Reach* in meters and an *Arc* in degrees. The defaults are a three-hit combo: two slashes and a finisher.",
    "Cada ataque tiene *Windup* (antes del golpe, cuando un golpe lo puede interrumpir), *Active* (el golpe), *Recovery*, *Reach* en metros y *Arc* en grados. Por defecto es un combo de tres golpes: dos cortes y un remate."),
   ("## Blocks and parries", "## Bloqueos y contraataques"),
   ("A raised guard stops *Block Reduction* percent of a hit from the front. Raise it just before the hit (*Parry Window*) to parry: no damage, and the attacker is staggered.",
    "La guardia arriba frena *Block Reduction* por ciento de un golpe de frente. Levantala justo antes del golpe (*Parry Window*) para repelerlo: no hace daño y el atacante queda aturdido."),
   ("## Enemies", "## Enemigos"),
   ("Turn *Player Controlled* off and fight from Events: walk up with the Behavior module, then [[melee.fighter.attack@1|Attack]] when [[melee.fighter.in-reach@1|In reach]].",
    "Apagá *Player Controlled* y peleá desde Events: acercate con el módulo Behavior y después [[melee.fighter.attack@1|Attack]] cuando esté [[melee.fighter.in-reach@1|In reach]]."),
   ("> Hits damage anything with a **Strand Stats** (see [[topic:health-and-damage|Health, damage and stats]]). Without animations, set *Weapon* to a pivot and it swings by itself.",
    "> Los golpes dañan todo lo que tiene **Strand Stats** (ver [[topic:health-and-damage|Vida, daño y estadísticas]]). Sin animaciones, poné un pivote en *Weapon* y se mueve solo.")],
  related=["melee.fighter.attack@1", "melee.fighter.block@1", "melee.event.on-hit@1", "topic:health-and-damage", "demo:arena-trial"]),
]
