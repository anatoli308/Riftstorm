# Historische README-Formeln

Diese Liste wurde am 2026-11-01 unverändert aus der vorherigen README übernommen,
um sie nicht zu verlieren. Die damaligen Häkchen sind keine heutige Test-Evidenz.
Vor Verwendung als Spezifikation muss die aktuelle Combat-Implementierung geprüft werden.

```text
Melee-Schaden    weapon + WeaponDamage + Strength/2    STR
Spell-Schaden    Intelligence/20                      INT
Ranged-Schaden   Agility/14                           AGI
Dodge           Agility/20                           AGI
Heal            CalculateSpellHeal(WIL/INT)           WIL/INT
Heal-Crit       Willpower/40                         WIL
```

Aktueller Status: [Projektstatus](PROJECT_STATUS.md).

Reviewed: 2026-11-01 (Archivierung, kein Formel-Audit)