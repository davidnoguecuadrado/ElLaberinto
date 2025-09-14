using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


public class Arma : Objeto
{
    public int Damage { get; set; }
    public int Range { get; set; }
    public List<TipoDamage> tipoDeDamage { get; set; }
    public bool DosManos { get; set; }

    public bool TieneDamage(TipoDamage tipoDamage)
    {
        return tipoDeDamage.Contains(tipoDamage);
    }
}

