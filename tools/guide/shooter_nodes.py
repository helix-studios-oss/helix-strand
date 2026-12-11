"""Guide pages of the official Shooter module (written to modules/shooter/unity)."""
from common import *
from core_nodes import N
from core_topics import T

TARGET = {"object": "target"}

SHOOTER_NODES = {
"shooter.gun.fire@1": N(
  ("Pulls a gun's trigger: it shoots when it is ready.", "Aprieta el gatillo de un arma: dispara cuando está lista."),
  [("Enemies and turrets that shoot at the player.", "Enemigos y torretas que le disparan al jugador."),
   ("Bursts: three shots in a row.", "Ráfagas: tres disparos seguidos.")],
  tips=[("> Player guns fire with their buttons without any Event. The fire rate, reloading and ammo still apply here.", "> Las armas del jugador disparan con sus botones sin ningún Event. La cadencia, la recarga y la munición se respetan igual acá."),
        ("> Use [[shooter.gun.aim-at@1|Aim at]] first so the shots go to the player.", "> Usá antes [[shooter.gun.aim-at@1|Aim at]] para que los disparos vayan al jugador.")],
  related=["shooter.gun.aim-at@1", "shooter.event.on-fire@1", "topic:guns-and-shooting"],
  examples=[ex(("Turret", "Torreta"), ("On the turret's gun, with Player Controlled off.", "En el arma de la torreta, con Player Controlled apagado."),
     ev(("Shoot", "Disparar"), [n("core.lifecycle.on-start@1")],
        [n("shooter.gun.aim-at@1", at={"object": "Player"}), while_(None, [n("shooter.gun.fire@1", shots=3), n("core.control.wait-seconds@1", seconds=1.5)])]))]),
"shooter.gun.reload@1": N(
  ("Reloads a gun from its spare bullets.", "Recarga un arma con sus balas de repuesto."),
  [("Enemies that reload behind cover.", "Enemigos que recargan detrás de una cobertura.")],
  tips=[("> Player guns reload with their reload button, and by themselves after the last bullet when *Auto Reload* is on.", "> Las armas del jugador recargan con su botón de recarga, y solas después de la última bala si *Auto Reload* está prendido.")],
  related=["shooter.event.on-reload@1", "shooter.gun.is-reloading@1"]),
"shooter.gun.add-ammo@1": N(
  ("Gives a gun spare bullets.", "Le da balas de repuesto a un arma."),
  [("Ammo pickups and supply crates.", "Cajas de munición y suministros.")],
  related=["shooter.gun.reserve@1", "shooter.gun.set-ammo@1"],
  examples=[ex(("Ammo box", "Caja de munición"), ("On the box, with a trigger collider. The player's gun is a child named Pistol.", "En la caja, con un collider trigger. El arma del jugador es un hijo llamado Pistol."),
     ev(("Take", "Tomar"), [n("unity.physics.on-trigger-enter@1", tag="Player")],
        [n("shooter.gun.add-ammo@1", gun={"object": "Pistol"}, amount=24), n("unity.gameobject.set-active@1", active=False)]))]),
"shooter.gun.set-ammo@1": N(
  ("Sets how many bullets a gun has.", "Pone cuántas balas tiene un arma."),
  [("Refilling at a checkpoint; empty guns at the start of a level.", "Recargar todo en un checkpoint; armas vacías al empezar un nivel.")],
  related=["shooter.gun.add-ammo@1"]),
"shooter.gun.aim-at@1": N(
  ("Makes a gun aim its shots at an object.", "Hace que un arma apunte sus disparos a un objeto."),
  [("Enemies, turrets and bosses shooting at the player.", "Enemigos, torretas y jefes disparándole al jugador.")],
  tips=[("> It aims at the middle of the object. Leave *at* empty to aim with the muzzle again.", "> Apunta al medio del objeto. Dejá *at* vacío para volver a apuntar con el cañón.")],
  related=["shooter.gun.fire@1"]),
"shooter.gun.set-damage@1": N(
  ("Changes how hard and how fast a gun shoots.", "Cambia cuánto daño hace y qué tan rápido dispara un arma."),
  [("Upgrades and power-ups.", "Mejoras y potenciadores.")],
  related=["shooter.gun.fire@1"]),
"shooter.gun.is-reloading@1": N(
  ("True while a gun reloads.", "Verdadera mientras un arma recarga."),
  [("Showing a reload bar; no running while reloading.", "Mostrar una barra de recarga; no correr mientras recarga.")],
  related=["shooter.gun.reload@1"]),
"shooter.gun.has-ammo@1": N(
  ("True when a gun has a bullet for its next shot.", "Verdadera cuando un arma tiene bala para el próximo disparo."),
  [("Enemies that switch to melee when they run out.", "Enemigos que pasan al cuerpo a cuerpo cuando se quedan sin balas.")],
  related=["shooter.gun.ammo@1"]),
"shooter.gun.ammo@1": N(
  ("Bullets in a gun's magazine.", "Balas en el cargador de un arma."),
  [("An ammo counter on screen.", "Un contador de balas en pantalla.")],
  related=["shooter.gun.reserve@1"]),
"shooter.gun.reserve@1": N(
  ("A gun's spare bullets.", "Las balas de repuesto de un arma."),
  [("Showing 12 / 48 on screen.", "Mostrar 12 / 48 en pantalla.")],
  related=["shooter.gun.ammo@1"]),
"shooter.event.on-fire@1": N(
  ("Fires on a gun's own Events each time it shoots.", "Se dispara en los Events de la propia arma cada vez que dispara."),
  [("The shot sound, a muzzle flash, camera shake.", "El sonido del disparo, un fogonazo, temblor de cámara.")],
  tips=[("> Args: `ammo` left in the magazine.", "> Args: `ammo`, las balas que quedan en el cargador.")],
  related=["shooter.event.on-hit@1"],
  examples=[ex(("Shot sound", "Sonido de disparo"), ("On the gun, with an Audio Source.", "En el arma, con un Audio Source."),
     ev(("Bang", "Bang"), [n("shooter.event.on-fire@1")], [n("audio.sound.play@1")]))]),
"shooter.event.on-hit@1": N(
  ("Fires on a gun's own Events when one of its bullets hits something.", "Se dispara en los Events de la propia arma cuando una de sus balas pega en algo."),
  [("Impact sparks, a hit marker, points for the shooter.", "Chispas de impacto, una marca de acierto, puntos para el que dispara.")],
  tips=[("> Target is what it hit. Args: `damage`, `distance`, `point`. The thing hit also gets When it is damaged (kind bullet).", "> Target es lo que golpeó. Args: `damage`, `distance`, `point`. Lo golpeado también recibe When it is damaged (kind bullet).")],
  related=["stats.damage.on-damage@1", "shooter.event.on-fire@1"]),
"shooter.event.on-reload@1": N(
  ("Fires on a gun's own Events when a reload starts.", "Se dispara en los Events de la propia arma cuando empieza una recarga."),
  [("The reload sound and animation.", "El sonido y la animación de recarga.")],
  tips=[("> Args: `seconds` it takes.", "> Args: `seconds` que tarda.")],
  related=["shooter.gun.reload@1"]),
"shooter.event.on-empty@1": N(
  ("Fires on a gun's own Events when the trigger is pulled with no bullets.", "Se dispara en los Events de la propia arma cuando se aprieta el gatillo sin balas."),
  [("The dry click; an 'out of ammo' message.", "El clic en seco; un mensaje de 'sin munición'.")],
  related=["shooter.gun.add-ammo@1"]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

SHOOTER_TOPICS = [
topic("guns-and-shooting", ("Guns and shooting", "Armas y disparos"), "crosshair", 50,
  ("Add guns to the player and to enemies; damage goes through Stats.", "Agregá armas al jugador y a los enemigos; el daño pasa por Stats."),
  [("## A gun for the player", "## Un arma para el jugador"),
   ("Add **Strand Gun** to a child of the player at the hand, pointing forward. With *Player Controlled* on it fires with the left mouse button or the right trigger and reloads with R. *Aim* picks where shots go: where the camera looks, at the mouse cursor (top-down games) or where the muzzle points.",
    "Agregá **Strand Gun** a un hijo del jugador a la altura de la mano, mirando hacia adelante. Con *Player Controlled* prendido dispara con el botón izquierdo del mouse o el gatillo derecho y recarga con R. *Aim* elige a dónde van los disparos: a donde mira la cámara, al cursor del mouse (juegos con vista de arriba) o a donde apunta el cañón."),
   ("## Settings", "## Ajustes"),
   ("*Damage*, *Fire Rate* and *Automatic*; *Magazine*, *Reserve* and *Reload Seconds*; *Spread* and *Pellets* (a shotgun); *Range*. *Projectile Speed* 0 hits at once; more makes bullets fly, with *Projectile Gravity* for grenades and *Blast Radius* for explosions.",
    "*Damage*, *Fire Rate* y *Automatic*; *Magazine*, *Reserve* y *Reload Seconds*; *Spread* y *Pellets* (una escopeta); *Range*. *Projectile Speed* en 0 pega al instante; más hace que las balas vuelen, con *Projectile Gravity* para granadas y *Blast Radius* para explosiones."),
   ("## Enemies and turrets", "## Enemigos y torretas"),
   ("Turn *Player Controlled* off and shoot from Events: [[shooter.gun.aim-at@1|Aim at]] the player, then [[shooter.gun.fire@1|Fire]].",
    "Apagá *Player Controlled* y disparale desde Events: [[shooter.gun.aim-at@1|Aim at]] al jugador y después [[shooter.gun.fire@1|Fire]]."),
   ("> Bullets damage anything with a **Strand Stats** (see [[topic:health-and-damage|Health, damage and stats]]) and push Rigidbodies. Sounds and effects go in [[shooter.event.on-fire@1|When it fires]] and [[shooter.event.on-hit@1|When a shot hits]].",
    "> Las balas dañan todo lo que tiene **Strand Stats** (ver [[topic:health-and-damage|Vida, daño y estadísticas]]) y empujan Rigidbodies. Los sonidos y efectos van en [[shooter.event.on-fire@1|When it fires]] y [[shooter.event.on-hit@1|When a shot hits]].")],
  ["shooter.gun.fire@1", "shooter.gun.aim-at@1", "shooter.event.on-hit@1", "topic:health-and-damage", "demo:arena-trial"]),
]
