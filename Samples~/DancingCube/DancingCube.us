// US4U67 sample: a cube that spins, pulses and changes color
#pragma strict

var spinSpeed : float = 90.0;
var pulseSize : float = 0.25;
var colorNames : String[] = ["red", "green", "blue"];

private var startScale : Vector3;
private var index : int = 0;

function Start() : void {
    startScale = transform.localScale;
    Debug.Log("DancingCube started!");
    CycleColors();
}

function Update() : void {
    transform.Rotate(0.0, spinSpeed * Time.deltaTime, 0.0);

    var pulse : float = 1.0 + Mathf.Sin(Time.time * 4.0) * pulseSize;
    transform.localScale = startScale * pulse;
}

function CycleColors() {
    while (true) {
        var rend : Renderer = GetComponent(Renderer);
        switch (colorNames[index]) {
            case "red":
                rend.material.color = Color.red;
                break;
            case "green":
                rend.material.color = Color.green;
                break;
            default:
                rend.material.color = Color.blue;
                break;
        }
        Debug.Log("Color: " + colorNames[index]);
        index = (index + 1) % colorNames.length;
        yield WaitForSeconds(1.0);
    }
}
