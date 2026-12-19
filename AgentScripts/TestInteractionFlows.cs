using StockSim.Runtime.Household;
using StockSim.Runtime.Player;
using UnityEngine;

public static class TestInteractionFlows
{
    public static string MovePlayerNear(string targetName, float offsetX, float offsetZ)
    {
        var rig = GameObject.Find("PlayerRig");
        var target = GameObject.Find(targetName);
        if (rig == null || target == null) return "ERROR: missing rig or target";

        var cc = rig.GetComponent<CharacterController>();
        cc.enabled = false;
        var rend = target.GetComponent<Renderer>();
        Vector3 tp = rend != null ? rend.bounds.center : target.transform.position;
        rig.transform.position = new Vector3(tp.x + offsetX, 0.12f, tp.z + offsetZ);
        Vector3 lookDir = new Vector3(tp.x - rig.transform.position.x, 0f, tp.z - rig.transform.position.z);
        if (lookDir.sqrMagnitude > 0.01f) rig.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        cc.enabled = true;

        var coord = rig.GetComponent<PlayerInteractionCoordinator>();
        return $"OK: Moved near {targetName} (dist={Vector3.Distance(rig.transform.position, tp):F2})";
    }

    public static string OpenOnE()
    {
        var coord = Object.FindAnyObjectByType<PlayerInteractionCoordinator>();
        if (coord == null) return "ERROR: no coordinator";
        coord.OpenActiveInteraction();
        return $"OK: menuOpen={coord.IsInteractionMenuOpen}, exploreActive={coord.FpsController.IsExploreActive}";
    }

    public static string TestHoverAndClick(string buttonObjectName)
    {
        var btnGo = GameObject.Find(buttonObjectName);
        if (btnGo == null) return "ERROR: button not found: " + buttonObjectName;

        var anim = btnGo.GetComponent<InteractionButtonAnimator>();
        var btn = btnGo.GetComponent<UnityEngine.UI.Button>();
        if (anim != null) anim.OnPointerEnter(null);
        if (btn != null) btn.onClick.Invoke();
        return $"OK: hovered & clicked {buttonObjectName}, targetScale={btnGo.transform.localScale}";
    }

    public static string TriggerOption(string optionId)
    {
        var coord = Object.FindAnyObjectByType<PlayerInteractionCoordinator>();
        if (coord == null) return "ERROR: no coordinator";
        coord.SelectOption(optionId);
        return $"OK: Selected {optionId}";
    }

    public static string CloseModal()
    {
        var coord = Object.FindAnyObjectByType<PlayerInteractionCoordinator>();
        if (coord == null) return "ERROR: no coordinator";
        coord.NotifyModalClosed();
        return $"OK: modalClosed, exploreActive={coord.FpsController.IsExploreActive}";
    }

    public static string CloseOrExit(bool exitTrading)
    {
        var coord = Object.FindAnyObjectByType<PlayerInteractionCoordinator>();
        if (coord == null) return "ERROR: no coordinator";

        if (exitTrading) coord.ExitTradingMode();
        else coord.DismissCurrentOptions();

        var fps = coord.FpsController;
        return $"OK: exploreActive={fps.IsExploreActive}, inTrading={coord.IsInTradingMode}";
    }
}
