using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public int vitalidadMaxima = 100;
    public int vitalidadActual = 100;
    public int manaMaxima = 500;
    public int manaActual = 500;
    public int agilidad = 5;

    void Start()
    {
      

    }
    public void DamageVitalidad(int damage) {
        vitalidadActual -= damage;
      
    }

    public void GastarMana(int manaGastado)
    {
        manaActual -= manaGastado;

    }
}
