using UnityEngine;

public class TrainingDummy : MonoBehaviour
{
    public int hitCount;
    public int totalDamage;
    private Renderer[] surfaces;
    private Color[] colors;
    private float flashUntil;
    private TextMesh label;

    private void Awake()
    {
        surfaces = GetComponentsInChildren<Renderer>();
        colors = new Color[surfaces.Length];
        for (int i = 0; i < surfaces.Length; i++) colors[i] = surfaces[i].material.color;
        label = GetComponentInChildren<TextMesh>();
    }

    public void ReceiveHit(int damage)
    {
        hitCount++;
        totalDamage += damage;
        flashUntil = Time.time + 0.18f;
        if (label != null) label.text = $"HIT {hitCount} / DAMAGE {totalDamage}";
    }

    private void Update()
    {
        for (int i = 0; i < surfaces.Length; i++)
            surfaces[i].material.color = Time.time < flashUntil ? Color.red : colors[i];
    }
}
