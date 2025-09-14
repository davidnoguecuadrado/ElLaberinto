using System.Collections.Generic;

public class Armadura : Objeto
{
    public Dictionary<TipoDamage,int> ResistenteTipoDeDamage { get; set; }
    public int FactorArmadura { get; set; }
    public PartesDelCuerpo partesDelCuerpo { get; set; }


}

