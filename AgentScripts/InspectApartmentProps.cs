using System.Collections.Generic;
using UnityEngine;

public static class InspectApartmentProps
{
    public static string Inspect()
    {
        var tempHome = GameObject.Find("Temp home");
        if (tempHome == null) return "ERROR: Temp home not found";

        var interesting = new List<string>();
        var floors = new List<string>();

        foreach (var t in tempHome.GetComponentsInChildren<Transform>(true))
        {
            string l = t.name.ToLowerInvariant();
            if (l.Contains("tv") || l.Contains("desk") || l.Contains("comp") || l.Contains("monitor") ||
                l.Contains("sofa") || l.Contains("couch") || l.Contains("bed") || l.Contains("table"))
            {
                var r = t.GetComponent<Renderer>();
                Vector3 pos = r != null ? r.bounds.center : t.position;
                Vector3 sz = r != null ? r.bounds.size : Vector3.zero;
                interesting.Add($"{t.name}@{pos}(sz={sz}, fwd={t.forward})");
            }
            if (l.Contains("floor") && t.GetComponent<Renderer>() != null)
            {
                var r = t.GetComponent<Renderer>();
                if (floors.Count < 8)
                {
                    floors.Add($"{t.name}@{r.bounds.center}(sz={r.bounds.size})");
                }
            }
        }

        // Check collider coverage on floors
        int floorColliders = 0;
        foreach (var r in tempHome.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.ToLowerInvariant().Contains("floor") && r.GetComponent<Collider>() != null)
                floorColliders++;
        }

        return $"Floors(sample)=[{string.Join(", ", floors)}]\nFloorColliders={floorColliders}\nProps=[{string.Join(", ", interesting)}]";
    }
}
