using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

public class PlayerEqipment : MonoBehaviour
{
    private List<Objeto> Objetos;

    private Armadura Cabeza;
    private Armadura Pecho;
    private Armadura BrazosDerecho;
    private Armadura BrazoIzquierda;
    private Armadura Pantalones;
    private Armadura ZapatoDerecho;
    private Armadura ZapatoIzquierda;

    private Arma BrazoArmaDerecha;
    private Arma BrazoArmaIzquierdo;

    private void AddObjeto(Objeto objeto) {
        Objetos.Add(objeto);
    }
    private void SetArmaduraCabeza(Armadura cabeza)
    {
        Cabeza = cabeza;
    }
    private void SetArmaduraPecho(Armadura pecho)
    {
        Pecho = pecho;
    }
    private void SetArmaduraBrazosDerecho(Armadura brazosDerecho)
    {
        BrazosDerecho = brazosDerecho;
    }
    private void SetArmaduraBrazoIzquierda(Armadura brazoIzquierda)
    {
        BrazoIzquierda = brazoIzquierda;
    }
    private void SetArmaduraPantalones(Armadura pantalones)
    {
        Pantalones = pantalones;
    }
    private void SetArmaduraZapatoDerecho(Armadura zapatoDerecho)
    {
        ZapatoDerecho = zapatoDerecho;
    }

    private void SetArmaduraZapatoIzquierda(Armadura zapatoIzquierda)
    {
        ZapatoIzquierda = zapatoIzquierda;
    }
    private void SetArmaBrazoDerecha(Arma armaBrazoDerecha)
    {
        if(!BrazoArmaIzquierdo.DosManos) BrazoArmaDerecha = armaBrazoDerecha;
    }
    private void SetArmaBrazoIzquierdo(Arma armaBrazoIzquierdo)
    {
        if (!BrazoArmaDerecha.DosManos) BrazoArmaIzquierdo = armaBrazoIzquierdo;
    }
}
