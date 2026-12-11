"""Guide pages of the official Stats module (written to modules/stats/unity)."""
from common import *
from core_nodes import N
from core_topics import T

TARGET = {"object": "target"}

def sig(type_, **params): return {"signal": type_, "params": params}

STATS_NODES = {
"stats.stat.value@1": N(
  ("The value of a stat with its modifiers.", "El valor de una estadística con sus modificadores."),
  [("Damage that grows with attack: damage = the attacker's attack.", "Daño que crece con el ataque: daño = el attack del atacante."),
   ("Showing stats in a character screen.", "Mostrar estadísticas en una pantalla de personaje.")],
  tips=[("> (base + flat modifiers) × (1 + percent modifiers / 100).", "> (base + modificadores fijos) × (1 + modificadores en % / 100).")],
  related=["stats.stat.add-modifier@1", "stats.stat.set-base@1", "topic:health-and-damage"]),
"stats.stat.set-base@1": N(
  ("Sets the base value of a stat.", "Pone el valor base de una estadística."),
  [("Level ups: +10 max-health.", "Subir de nivel: +10 de max-health."), ("Difficulty: enemies with more health on hard.", "Dificultad: enemigos con más vida en difícil.")],
  tips=[("> Attributes it is the maximum of drop to the new maximum when it goes down. Raising it does not fill them: use Fill attribute.", "> Los atributos de los que es el máximo bajan al nuevo máximo si baja. Subirlo no los llena: usá Fill attribute.")],
  related=["stats.stat.add-modifier@1", "stats.attribute.fill@1"]),
"stats.stat.add-modifier@1": N(
  ("Changes a stat for a while or until removed.", "Cambia una estadística por un rato o hasta que se saque."),
  [("Equipment: a sword gives +5 attack while equipped.", "Equipo: una espada da +5 de ataque mientras está equipada."),
   ("A potion: +50% speed for 10 seconds.", "Una poción: +50% de velocidad por 10 segundos.")],
  tips=[("> Give it a name: adding it again with the same name replaces it instead of stacking, and Remove modifier takes it off by name.", "> Ponele un nombre: agregarlo de nuevo con el mismo nombre lo reemplaza en vez de sumarse, y Remove modifier lo saca por nombre.")],
  related=["stats.stat.remove-modifier@1", "stats.effect.add@1", "topic:health-and-damage"]),
"stats.stat.remove-modifier@1": N(
  ("Removes the modifiers with a name.", "Saca los modificadores con un nombre."),
  [("Unequipping a sword.", "Desequipar una espada.")],
  related=["stats.stat.add-modifier@1"]),
"stats.attribute.value@1": N(
  ("The current value of an attribute, such as health.", "El valor actual de un atributo, como la vida."),
  [("Showing health in a message or a UI text.", "Mostrar la vida en un mensaje o un texto de UI.")],
  related=["stats.attribute.percent@1", "stats.attribute.max@1"]),
"stats.attribute.max@1": N(
  ("The maximum of an attribute: the value of its max stat.", "El máximo de un atributo: el valor de su estadística máxima."),
  [("Healing half of the maximum.", "Curar la mitad del máximo.")],
  related=["stats.attribute.value@1"]),
"stats.attribute.percent@1": N(
  ("How full an attribute is, from 0 to 100.", "Qué tan lleno está un atributo, de 0 a 100."),
  [("Low health warnings: below 25, play a heartbeat.", "Avisos de poca vida: abajo de 25, sonar un latido."), ("Health bars made with UI.", "Barras de vida hechas con UI.")],
  tips=[("> A **Strand Health Bar** shows one above an object without any Event.", "> Un **Strand Health Bar** muestra una arriba de un objeto sin ningún Event.")],
  related=["stats.attribute.value@1"]),
"stats.attribute.change@1": N(
  ("Adds to or takes from an attribute.", "Suma o resta a un atributo."),
  [("Healing potions: +30 health.", "Pociones de curación: +30 de vida."),
   ("Spending stamina on a dodge, only if there is enough (turn on *Needs enough*).", "Gastar stamina en una esquiva, solo si alcanza (prendé *Needs enough*).")],
  tips=[("> It is not damage: defense does not lower it and When it is damaged does not fire. To hurt, use Damage.", "> No es daño: la defensa no lo reduce y When it is damaged no se dispara. Para lastimar, usá Damage.")],
  related=["stats.damage.deal@1", "stats.attribute.on-change@1"],
  examples=[ex(("Healing potion", "Poción de curación"), ("On the potion, with a trigger collider.", "En la poción, con un collider trigger."),
     ev(("Drink", "Tomar"), [n("unity.physics.on-trigger-enter@1", tag="Player")],
        [n("stats.attribute.change@1", target=TARGET, attribute="health", amount=30), n("unity.gameobject.set-active@1", active=False)]))]),
"stats.attribute.set@1": N(
  ("Sets an attribute, kept between 0 and its maximum.", "Pone un atributo, entre 0 y su máximo."),
  [("Starting a boss fight with the boss at half health.", "Empezar la pelea con un jefe con media vida.")],
  related=["stats.attribute.fill@1"]),
"stats.attribute.fill@1": N(
  ("Fills an attribute to its maximum.", "Llena un atributo hasta su máximo."),
  [("Respawning; resting at a campfire; a full heal.", "Reaparecer; descansar en una fogata; una curación completa.")],
  related=["stats.attribute.set@1"]),
"stats.attribute.is-empty@1": N(
  ("True when an attribute is at 0.", "Verdadera cuando un atributo está en 0."),
  [("No sprint without stamina.", "No correr sin stamina.")],
  related=["stats.damage.is-dead@1"]),
"stats.damage.deal@1": N(
  ("Hurts an object: defense lowers the amount, which comes off its health.", "Lastima un objeto: la defensa reduce la cantidad, que se resta de su vida."),
  [("Traps, lava, falling rocks.", "Trampas, lava, rocas que caen."), ("Explosions that hurt everything nearby.", "Explosiones que lastiman todo lo que está cerca.")],
  tips=[("> Health goes down by amount × 100 / (100 + defense): 100 defense halves damage.", "> La vida baja cantidad × 100 / (100 + defensa): 100 de defensa reduce el daño a la mitad."),
        ("> Objects without a Strand Stats still get When it is damaged: crates and windows can break.", "> Los objetos sin Strand Stats igual reciben When it is damaged: cajas y ventanas se pueden romper."),
        ("> Shooter and Melee deal their damage this way, with kind bullet and melee.", "> Shooter y Melee hacen su daño así, con kind bullet y melee.")],
  related=["stats.damage.on-damage@1", "stats.attribute.on-empty@1", "topic:health-and-damage"],
  examples=[ex(("Spikes", "Pinchos"), ("On the spikes, with a trigger collider.", "En los pinchos, con un collider trigger."),
     ev(("Hurt", "Lastimar"), [n("unity.physics.on-trigger-enter@1", tag="Player")],
        [n("stats.damage.deal@1", target=TARGET, amount=20, kind="spikes")]))]),
"stats.damage.is-dead@1": N(
  ("True when the object has stats and its health is at 0.", "Verdadera cuando el objeto tiene estadísticas y su vida está en 0."),
  [("Dead enemies do not attack.", "Los enemigos muertos no atacan.")],
  related=["stats.attribute.on-empty@1"]),
"stats.effect.add@1": N(
  ("Puts a timed effect on an object.", "Pone un efecto con tiempo en un objeto."),
  [("Poison: -5 health every second for 6 seconds.", "Veneno: -5 de vida por segundo durante 6 segundos."),
   ("Slowed: -40% speed for 3 seconds.", "Lento: -40% de velocidad por 3 segundos."),
   ("A healing aura: +3 health every second while inside.", "Un aura curativa: +3 de vida por segundo mientras está adentro.")],
  tips=[("> Adding it again renews it with the new values and time; it does not stack.", "> Agregarlo de nuevo lo renueva con los nuevos valores y tiempo; no se acumula."),
        ("> The change per second is not damage: defense does not lower it.", "> El cambio por segundo no es daño: la defensa no lo reduce.")],
  related=["stats.effect.remove@1", "stats.effect.has@1", "stats.effect.on-start@1"]),
"stats.effect.remove@1": N(
  ("Ends an effect now.", "Termina un efecto ya."),
  [("Antidotes, cleanses, leaving a healing aura.", "Antídotos, purificaciones, salir de un aura curativa.")],
  related=["stats.effect.add@1"]),
"stats.effect.has@1": N(
  ("True while the object has an effect.", "Verdadera mientras el objeto tiene un efecto.")
  , [("Frozen enemies do not move.", "Los enemigos congelados no se mueven.")],
  related=["stats.effect.add@1"]),
"stats.attribute.on-change@1": N(
  ("Fires on an object's own Events when one of its attributes changes.", "Se dispara en los Events del propio objeto cuando cambia uno de sus atributos."),
  [("Updating a UI text; a heal sound when it goes up.", "Actualizar un texto de UI; un sonido de curación cuando sube.")],
  tips=[("> Args: `attribute`, `value`, `previous`, `change`. Target is who caused it. Regeneration does not fire it.", "> Args: `attribute`, `value`, `previous`, `change`. Target es quien lo causó. La regeneración no lo dispara.")],
  related=["stats.attribute.on-empty@1"]),
"stats.attribute.on-empty@1": N(
  ("Fires on an object's own Events when an attribute reaches 0.", "Se dispara en los Events del propio objeto cuando un atributo llega a 0."),
  [("Death: play an animation, drop loot, destroy the enemy.", "Muerte: reproducir una animación, soltar botín, destruir al enemigo."),
   ("Exhaustion when stamina runs out.", "Cansancio cuando se acaba la stamina.")],
  tips=[("> It fires once, when the attribute gets to 0, not again while it stays there. Target is who caused it: give the killer points.", "> Se dispara una vez, cuando el atributo llega a 0, no de nuevo mientras sigue ahí. Target es quien lo causó: dale puntos al que lo mató.")],
  related=["stats.damage.on-damage@1", "topic:health-and-damage"],
  examples=[ex(("Enemy death", "Muerte de un enemigo"), ("On the enemy.", "En el enemigo."),
     ev(("Die", "Morir"), [n("stats.attribute.on-empty@1", attribute="health")],
        [n("unity.gameobject.destroy@1", delay=0.2)]))]),
"stats.damage.on-damage@1": N(
  ("Fires on an object's own Events when something damages it.", "Se dispara en los Events del propio objeto cuando algo lo daña."),
  [("A hurt sound and a red flash.", "Un sonido de dolor y un destello rojo."), ("Breaking crates that have no stats.", "Romper cajas que no tienen estadísticas.")],
  tips=[("> Args: `amount` (after defense) and `kind`. Target is who did it. *kind* filters: bullet, melee, fire…", "> Args: `amount` (después de la defensa) y `kind`. Target es quien lo hizo. *kind* filtra: bullet, melee, fire…")],
  related=["stats.damage.deal@1", "stats.attribute.on-empty@1"]),
"stats.effect.on-start@1": N(
  ("Fires on an object's own Events when it gets an effect it did not have.", "Se dispara en los Events del propio objeto cuando recibe un efecto que no tenía."),
  [("Turning a character green while poisoned.", "Poner verde a un personaje mientras está envenenado.")],
  related=["stats.effect.on-end@1"]),
"stats.effect.on-end@1": N(
  ("Fires on an object's own Events when an effect runs out or is removed.", "Se dispara en los Events del propio objeto cuando un efecto se termina o se saca."),
  [("Back to the normal color.", "Volver al color normal.")],
  related=["stats.effect.on-start@1"]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

STATS_TOPICS = [
topic("health-and-damage", ("Health, damage and stats", "Vida, daño y estadísticas"), "heart-pulse", 49,
  ("Give things health, hurt them, and change stats with equipment and effects.", "Dale vida a las cosas, lastimalas y cambiá estadísticas con equipo y efectos."),
  [("## Stats and attributes", "## Estadísticas y atributos"),
   ("Add **Strand Stats** to the player, an enemy or a barrel. *Stats* are numbers such as max-health, attack and defense. *Attributes* go between 0 and a stat: health up to max-health, stamina up to max-stamina, and can regenerate after a delay.",
    "Agregá **Strand Stats** al jugador, a un enemigo o a un barril. Las *stats* son números como max-health, attack y defense. Los *atributos* van entre 0 y una stat: health hasta max-health, stamina hasta max-stamina, y pueden regenerarse después de un rato."),
   ("## Damage", "## Daño"),
   ("[[stats.damage.deal@1|Damage]] takes health away after defense and fires [[stats.damage.on-damage@1|When it is damaged]]; at 0, [[stats.attribute.on-empty@1|When health runs out]] fires once. Shooter and Melee hurt through it too.",
    "[[stats.damage.deal@1|Damage]] saca vida después de la defensa y dispara [[stats.damage.on-damage@1|When it is damaged]]; en 0 se dispara una vez [[stats.attribute.on-empty@1|When health runs out]]. Shooter y Melee también lastiman con él."),
   ("## Modifiers and effects", "## Modificadores y efectos"),
   ("[[stats.stat.add-modifier@1|Add modifier]] changes a stat for a while or until removed (a sword, a potion). [[stats.effect.add@1|Add effect]] adds a timed change and a pulse every second (poison, burning, healing).",
    "[[stats.stat.add-modifier@1|Add modifier]] cambia una stat por un rato o hasta que se saque (una espada, una poción). [[stats.effect.add@1|Add effect]] agrega un cambio con tiempo y un pulso por segundo (veneno, fuego, curación)."),
   ("> A **Strand Health Bar** shows an attribute above an object. Stats save with the game on objects with a Save State.",
    "> Un **Strand Health Bar** muestra un atributo arriba de un objeto. Las estadísticas se guardan con la partida en objetos con Save State.")],
  ["stats.damage.deal@1", "stats.attribute.on-empty@1", "stats.stat.add-modifier@1"]),
]
