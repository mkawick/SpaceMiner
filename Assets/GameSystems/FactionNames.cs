// What each faction calls the same building or unit. Code uses the IDs; the UI shows these names.
// Grix speak Croatian, Fernmark German, the Postibule Sanctuary Swedish.
public static class FactionNames
{
    public static string Name(BuildingId id, CombatFaction faction)
    {
        switch (id)
        {
            case BuildingId.WorkerFactory:
                return Pick(faction, grix: "Tvornica", fernmark: "Roboterstube", postibule: "Robotkammare", english: "Worker Factory");
            case BuildingId.Storage:
                return Pick(faction, grix: "Skladište", fernmark: "Lager", postibule: "Förråd", english: "Storage Depot");
            case BuildingId.Refinery:
                return Pick(faction, grix: "Rafinerija", fernmark: "Raffinerie", postibule: "Raffinaderi", english: "Refinery");
            case BuildingId.Generator: // the Grix don't build these
                return Pick(faction, grix: "Generator", fernmark: "Kraftwerk", postibule: "Kraftverk", english: "Power Generator");
            case BuildingId.PowerPole:
                return Pick(faction, grix: "Relej", fernmark: "Strommast", postibule: "Relä", english: "Power Pole");
            case BuildingId.Watchtower:
                return Pick(faction, grix: "Stražarnica", fernmark: "Wachturm", postibule: "Vakttorn", english: "Watchtower");
            default:
                return id.ToString();
        }
    }

    public static string Name(UnitId id, CombatFaction faction)
    {
        switch (id)
        {
            // Proposed names, to be confirmed.
            case UnitId.WorkerBot:   return Pick(faction, grix: "Rudar", fernmark: "Schürfer", postibule: "Grävare", english: "Miner");
            case UnitId.BuilderBot:  return Pick(faction, grix: "Graditelj", fernmark: "Baumeister", postibule: "Byggare", english: "Builder");
            case UnitId.DefenderBot: return Pick(faction, grix: "Čuvar", fernmark: "Verteidiger", postibule: "Försvarare", english: "Defender");
            case UnitId.AttackerBot: return Pick(faction, grix: "Napadač", fernmark: "Angreifer", postibule: "Anfallare", english: "Attacker");
            case UnitId.DefenceShip: return Pick(faction, grix: "Stražar", fernmark: "Wächter", postibule: "Väktare", english: "Defence ship");
            case UnitId.AttackShip:  return Pick(faction, grix: "Jurišnik", fernmark: "Stürmer", postibule: "Stormare", english: "Attack ship");
            case UnitId.Gatherer:    return Pick(faction, grix: "Prijevoznik", fernmark: "Sammler", postibule: "Bärare", english: "Gatherer");
            default:
                return id.ToString();
        }
    }

    public static string English(BuildingId id)
    {
        switch (id)
        {
            case BuildingId.WorkerFactory: return "Bot Factory";
            case BuildingId.Storage: return "Storage Depot";
            case BuildingId.Refinery: return "Refinery";
            case BuildingId.Generator: return "Power Generator";
            case BuildingId.PowerPole: return "Power Pole";
            case BuildingId.Watchtower: return "Watchtower";
            default: return id.ToString();
        }
    }

    public static string English(UnitId id)
    {
        switch (id)
        {
            case UnitId.WorkerBot: return "Miner";
            case UnitId.BuilderBot: return "Builder";
            case UnitId.DefenderBot: return "Defender";
            case UnitId.AttackerBot: return "Attacker";
            case UnitId.DefenceShip: return "Defence ship";
            case UnitId.AttackShip: return "Attack ship";
            case UnitId.Gatherer: return "Gatherer";
            default: return id.ToString();
        }
    }

    private static string Pick(CombatFaction faction, string grix, string fernmark, string postibule, string english)
    {
        switch (faction)
        {
            case CombatFaction.Grix: return grix;
            case CombatFaction.Fernmark: return fernmark;
            case CombatFaction.PostibuleSanctuary: return postibule;
            default: return english;
        }
    }
}
