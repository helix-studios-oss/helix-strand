"""Guide pages of the official Freeflow module (written to modules/freeflow/unity)."""
from common import *
from core_nodes import N
from core_topics import T

FREEFLOW_NODES = {
"freeflow.fighter.press@1": N(
  ("Presses a freeflow button for a fighter: strike, counter, evade, stun or takedown, done now or as soon as the move under way lets it.", "Aprieta un botón de freeflow por un luchador: golpe, contraataque, esquiva, aturdir o derribo, ahora o apenas el movimiento en curso lo deje."),
  [("A tutorial that shows a counter by itself.", "Un tutorial que muestra un contraataque solo."),
   ("A companion fighter driven by Events.", "Un luchador compañero manejado con Events.")],
  tips=[("> The press is kept for the fighter's *Buffer time*, like a button pressed during a blow. The player's own buttons (the *Player* section, or the Freeflow actions of an Action Set) do not need it.", "> El apretón se guarda el *Buffer time* del luchador, como un botón apretado durante un golpe. Los botones del jugador (la sección *Player*, o las acciones Freeflow de un Action Set) no lo necesitan.")],
  related=["freeflow.fighter.is@1", "freeflow.event.on-hit@1", "topic:freeflow"],
  examples=[ex(("Counter on cue", "Contraataque a tiempo"), ("On each enemy (a Strand Freeflow Enemy): its warning makes the fighter counter by itself.", "En cada enemigo (un Strand Freeflow Enemy): su aviso hace que el luchador contraataque solo."),
     ev(("Teach counter", "Enseñar contraataque"), [n("freeflow.event.on-telegraph@1")], [n("freeflow.fighter.press@1", fighter=TARGET, action="counter")]))]),
"freeflow.fighter.is@1": N(
  ("True while a freeflow fighter is doing that: free, striking, countering, evading, stunning, doing a takedown, reeling from a hit, or dead.", "Verdadera mientras un luchador de freeflow hace eso: libre, golpeando, contraatacando, esquivando, aturdiendo, derribando, recibiendo un golpe o muerto."),
  [("Hiding the combo counter while the fighter is free.", "Ocultar el contador de combo cuando el luchador está libre."),
   ("Playing a whoosh only while it evades.", "Un sonido de aire solo mientras esquiva.")],
  related=["freeflow.fighter.press@1", "freeflow.fight.is@1"]),
"freeflow.fighter.takedown-ready@1": N(
  ("True when the combo has charged the takedown: the Takedown button finishes the enemy in front at once.", "Verdadera cuando el combo cargó el derribo: el botón Takedown termina al enemigo de enfrente de una."),
  [("Lighting up a takedown icon on the HUD.", "Encender un ícono de derribo en el HUD.")],
  tips=[("> It is charged at *Takedown combo* (6) blows and spent by the takedown. Enemies lying down can always be finished with a ground takedown.", "> Se carga a los *Takedown combo* (6) golpes y el derribo lo gasta. A los enemigos en el suelo siempre se los puede terminar con un derribo en el suelo.")],
  related=["freeflow.event.on-combo@1", "freeflow.fighter.combo@1"]),
"freeflow.fighter.combo@1": N(
  ("Blows landed in a row. A miss, a hit taken or a pause longer than the combo window breaks it.", "Golpes acertados seguidos. Un golpe al aire, recibir un golpe o una pausa más larga que la ventana de combo lo cortan."),
  [("The combo counter of the HUD.", "El contador de combo del HUD."),
   ("A score bonus at the end of the fight.", "Un bonus de puntaje al final de la pelea.")],
  related=["freeflow.fighter.best-combo@1", "freeflow.event.on-combo@1"]),
"freeflow.fighter.best-combo@1": N(
  ("The longest combo of a fighter so far.", "El combo más largo del luchador hasta ahora."),
  [("A results screen: best combo.", "Una pantalla de resultados: mejor combo.")],
  related=["freeflow.fighter.combo@1"]),
"freeflow.enemy.attack@1": N(
  ("Gives an enemy its turn to attack now, out of the Director's order: its warning goes on and it runs in to strike.", "Le da a un enemigo su turno de atacar ya, fuera del orden del Director: se le enciende el aviso y corre a golpear."),
  [("A boss that attacks when the player picks up an item.", "Un jefe que ataca cuando el jugador agarra un objeto."),
   ("Scripted attacks in a tutorial.", "Ataques guionados en un tutorial.")],
  tips=[("> Finishes as not done when the enemy is busy (stunned, down, attacking) or its fight is not on.", "> Termina como no cumplido si el enemigo está ocupado (aturdido, en el suelo, atacando) o su pelea no empezó.")],
  related=["freeflow.event.on-telegraph@1", "freeflow.enemy.is@1"]),
"freeflow.enemy.is@1": N(
  ("True while an enemy of a freeflow fight is doing that: circling, running in, attacking, reeling, stunned, dazed, down, getting up or dead.", "Verdadera mientras un enemigo de una pelea freeflow hace eso: rodeando, corriendo a atacar, atacando, recibiendo un golpe, aturdido, mareado, en el suelo, levantándose o muerto."),
  [("A groan loop only while it is stunned.", "Un quejido en loop solo mientras está aturdido.")],
  tips=[("> *Dazed* is stunned because its daze meter broke (heavy blows fill it).", "> *Dazed* es aturdido porque se le rompió el medidor de mareo (los golpes pesados lo llenan).")],
  related=["freeflow.event.on-dazed@1", "freeflow.event.on-knocked-down@1"]),
"freeflow.fight.begin@1": N(
  ("Starts a freeflow fight now, whatever the distance. Fights also start by themselves when the fighter comes near an enemy.", "Empieza una pelea freeflow ya, a cualquier distancia. Las peleas también empiezan solas cuando el luchador se acerca a un enemigo."),
  [("An ambush when a door opens.", "Una emboscada cuando se abre una puerta."),
   ("An arena that starts after a countdown.", "Una arena que empieza después de una cuenta regresiva.")],
  tips=[("> Set the Director's *Start radius* to 0 to start it only from here. Finishes as not done when it already started or ended, or it has no fighter or no enemy standing.", "> Poné el *Start radius* del Director en 0 para que empiece solo desde acá. Termina como no cumplido si ya empezó o terminó, o no tiene luchador o enemigos en pie.")],
  related=["freeflow.event.on-fight-start@1", "freeflow.fight.is@1"],
  examples=[ex(("Ambush", "Emboscada"), ("On the Fight object (the Strand Freeflow Director).", "En el objeto Fight (el Strand Freeflow Director)."),
     ev(("Ambush", "Emboscada"), [n("core.lifecycle.on-start@1")], [n("core.control.wait-seconds@1", seconds=2), n("freeflow.fight.begin@1")]))]),
"freeflow.fight.slow-enemies@1": N(
  ("Slows a fight's enemies (their animations, movement and timers) while the fighter keeps its pace.", "Hace más lentos a los enemigos de una pelea (animaciones, movimiento y tiempos) mientras el luchador sigue a su ritmo."),
  [("A focus power-up: three seconds of slow motion.", "Un power-up de concentración: tres segundos en cámara lenta."),
   ("A dramatic last blow.", "Un último golpe dramático.")],
  tips=[("> A perfect dodge does this by itself. *Seconds* are real seconds; the slowest request wins.", "> Una esquiva perfecta lo hace sola. Los *seconds* son segundos reales; gana el pedido más lento.")],
  related=["freeflow.event.on-evade@1"]),
"freeflow.fight.is@1": N(
  ("True while a freeflow fight is in that state: waiting for the fighter, on, won or lost.", "Verdadera mientras la pelea freeflow está en ese estado: esperando al luchador, en curso, ganada o perdida."),
  [("Locking the arena doors while the fight is on.", "Cerrar las puertas de la arena mientras dura la pelea.")],
  related=["freeflow.event.on-fight-end@1", "freeflow.fight.enemies-left@1"]),
"freeflow.fight.enemies-left@1": N(
  ("How many enemies of a fight are still alive.", "Cuántos enemigos de la pelea siguen vivos."),
  [("A counter on the HUD: enemies left.", "Un contador en el HUD: enemigos restantes.")],
  related=["freeflow.fight.is@1"]),
"freeflow.event.on-hit@1": N(
  ("Fires on a fighter's own Events for every blow that lands. Target is the enemy.", "Se dispara en los Events del propio luchador por cada golpe que acierta. Target es el enemigo."),
  [("A punch sound, sparks and a short hit stop.", "Un sonido de piña, chispas y una pausa corta."),
   ("Bigger effects on heavy blows only (kind: heavy).", "Efectos más grandes solo en los golpes pesados (kind: heavy).")],
  tips=[("> *Kind* filters. Args: `kind` (strike, heavy, counter, stun, takedown), `combo` (after the blow), `beatdown` (a blow on a stunned enemy).", "> *Kind* filtra. Args: `kind` (strike, heavy, counter, stun, takedown), `combo` (después del golpe), `beatdown` (un golpe a un enemigo aturdido).")],
  related=["freeflow.event.on-hurt@1", "freeflow.fighter.combo@1"]),
"freeflow.event.on-hurt@1": N(
  ("Fires on the Events of whoever a freeflow blow lands on: an enemy hit by the fighter, or the fighter hit by an enemy. Target is who hit it.", "Se dispara en los Events de quien recibe un golpe freeflow: un enemigo golpeado por el luchador, o el luchador golpeado por un enemigo. Target es quien pegó."),
  [("A grunt from the enemy that was hit.", "Un quejido del enemigo golpeado."),
   ("A red flash on the screen when the player is hit.", "Un destello rojo en pantalla cuando golpean al jugador.")],
  tips=[("> Args: `kind` (the blow's kind, or *enemy* for blows on the fighter) and `damage`.", "> Args: `kind` (el tipo de golpe, o *enemy* para golpes al luchador) y `damage`.")],
  related=["freeflow.event.on-hit@1"]),
"freeflow.event.on-counter@1": N(
  ("Fires on a fighter's own Events when it starts a counter: on a warned attack, or the dodge counter after a perfect dodge. Target is the attacker.", "Se dispara en los Events del propio luchador cuando empieza un contraataque: sobre un ataque avisado, o el contraataque después de una esquiva perfecta. Target es el atacante."),
  [("A counter sound and a flash on the attacker.", "Un sonido de contraataque y un destello en el atacante.")],
  tips=[("> Args: `dodge` (true for the dodge counter).", "> Args: `dodge` (true para el contraataque de esquiva).")],
  related=["freeflow.event.on-telegraph@1", "freeflow.event.on-evade@1"]),
"freeflow.event.on-evade@1": N(
  ("Fires on a fighter's own Events when it evades. Target is the enemy it vaults over, if any.", "Se dispara en los Events del propio luchador cuando esquiva. Target es el enemigo que salta, si hay uno."),
  [("A slow-motion sound and a blue tint on a perfect dodge.", "Un sonido de cámara lenta y un tinte azul en una esquiva perfecta.")],
  tips=[("> Args: `perfect` (it started just before an enemy blow landed: the enemies slow down and the next strike is a dodge counter) and `vault`.", "> Args: `perfect` (empezó justo antes de que pegara un enemigo: los enemigos se ponen lentos y el próximo golpe es un contraataque de esquiva) y `vault`.")],
  related=["freeflow.fight.slow-enemies@1", "freeflow.event.on-counter@1"]),
"freeflow.event.on-combo@1": N(
  ("Fires on a fighter's own Events when its combo reaches a moment: freeflow starts, the takedown is charged, or every 10 blows.", "Se dispara en los Events del propio luchador cuando su combo llega a un momento: empieza el freeflow, se carga el derribo, o cada 10 golpes."),
  [("A crowd cheer every 10 blows.", "Un grito del público cada 10 golpes."),
   ("A glow on the fighter while in freeflow.", "Un brillo en el luchador mientras está en freeflow.")],
  tips=[("> *Event* filters. Args: `event` and `combo`.", "> *Event* filtra. Args: `event` y `combo`.")],
  related=["freeflow.fighter.takedown-ready@1", "freeflow.fighter.combo@1"]),
"freeflow.event.on-telegraph@1": N(
  ("Fires on an enemy's own Events when it gets its turn to attack and its warning goes on: it can be countered from now on. Target is the fighter.", "Se dispara en los Events del propio enemigo cuando le toca atacar y se le enciende el aviso: desde ahora se lo puede contraatacar. Target es el luchador."),
  [("A warning sound over the enemy.", "Un sonido de aviso sobre el enemigo.")],
  tips=[("> The Strand Freeflow Enemy also shows a marker over its head (its *Warning* section). Args: `attack` (the state of its blow).", "> El Strand Freeflow Enemy también muestra un marcador sobre la cabeza (su sección *Warning*). Args: `attack` (el estado de su golpe).")],
  related=["freeflow.event.on-counter@1", "freeflow.enemy.attack@1"]),
"freeflow.event.on-dazed@1": N(
  ("Fires on an enemy's own Events when its daze meter breaks: it staggers on the spot, open to blows. Target is the fighter.", "Se dispara en los Events del propio enemigo cuando se le rompe el medidor de mareo: queda tambaleando, abierto a los golpes. Target es el luchador."),
  [("Little stars over its head.", "Estrellitas sobre la cabeza.")],
  tips=[("> Args: `seconds` (how long the daze lasts).", "> Args: `seconds` (cuánto dura el mareo).")],
  related=["freeflow.enemy.is@1"]),
"freeflow.event.on-knocked-down@1": N(
  ("Fires on an enemy's own Events when it is knocked to the ground. Target is the fighter.", "Se dispara en los Events del propio enemigo cuando lo tiran al suelo. Target es el luchador."),
  [("A thud and a dust puff.", "Un golpe seco y una nube de polvo.")],
  related=["freeflow.enemy.is@1", "freeflow.fighter.takedown-ready@1"]),
"freeflow.event.on-fight-start@1": N(
  ("Fires on the fight's own Events (the Strand Freeflow Director) when the fight starts.", "Se dispara en los Events de la pelea (el Strand Freeflow Director) cuando empieza."),
  [("Fight music.", "Música de pelea."),
   ("Locking the doors of the room.", "Cerrar las puertas de la sala.")],
  related=["freeflow.event.on-fight-end@1", "freeflow.fight.begin@1"]),
"freeflow.event.on-fight-end@1": N(
  ("Fires on the fight's own Events when the fight ends: won (every enemy down for good) or lost (the fighter died).", "Se dispara en los Events de la pelea cuando termina: ganada (todos los enemigos caídos para siempre) o perdida (el luchador murió)."),
  [("Opening the doors and showing the results.", "Abrir las puertas y mostrar los resultados.")],
  tips=[("> Args: `won`.", "> Args: `won`.")],
  related=["freeflow.event.on-fight-start@1", "freeflow.fighter.best-combo@1"]),
}

FREEFLOW_TOPICS = [
T("freeflow", ("Freeflow fights", "Peleas freeflow"), "hand-fist", 54,
  ("Strand Freeflow fights a group of enemies with strikes that glide to them, counters, evades, stuns and takedowns.", "Strand Freeflow pelea contra un grupo de enemigos con golpes que se deslizan hasta ellos, contraataques, esquivas, aturdimientos y derribos."),
  [("## Setting it up", "## Prepararlo"),
   ("Add **Strand Freeflow Fighter** to the player's Strand Character, then **GameObject > Strand > Freeflow > Fight**: a Director with three enemies. Swap the enemies' capsules for your models and point *Moves* and the enemies' *Animation* at your Animator states, with the start, impact and end seconds of each clip.",
    "Agregá **Strand Freeflow Fighter** al Strand Character del jugador, y después **GameObject > Strand > Freeflow > Fight**: un Director con tres enemigos. Cambiá las cápsulas de los enemigos por tus modelos y apuntá *Moves* y la *Animation* de los enemigos a tus estados del Animator, con los segundos de inicio, impacto y fin de cada clip."),
   ("## Fighting", "## Pelear"),
   ("Strike glides to the enemy you point at and lands on the clip's impact frame. When an enemy's warning lights up, Counter before it lands. Evade hops away or vaults over an enemy; just before a blow lands it is a perfect dodge: the enemies slow down and your next strike is a dodge counter. Stun dazes a group, and a long combo readies a takedown.",
    "Strike se desliza hasta el enemigo al que apuntás y pega en el cuadro de impacto del clip. Cuando a un enemigo se le enciende el aviso, Counter antes de que pegue. Evade salta lejos o por encima de un enemigo; justo antes de que pegue un golpe es una esquiva perfecta: los enemigos se ponen lentos y tu próximo golpe es un contraataque. Stun marea a un grupo, y un combo largo carga un derribo."),
   ("## Camera", "## Cámara"),
   ("With the Strand Camera module, **GameObject > Strand > Freeflow > Fight Shot** (with the Director selected) makes a Fight shot that pulls back as the enemies spread out; the Director shows it while the fight is on.",
    "Con el módulo Strand Camera, **GameObject > Strand > Freeflow > Fight Shot** (con el Director seleccionado) arma un plano Fight que se aleja a medida que los enemigos se abren; el Director lo muestra mientras dura la pelea.")],
  related=["freeflow.fighter.press@1", "freeflow.event.on-hit@1", "topic:melee-combat"]),
]
