using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

[DefaultExecutionOrder(100)]
public class CameraFollow : MonoBehaviour
{
    private GameObject player;
    private Vector3 offset;
    public float smoothing = 5f;
    // Start is called before the first frame update
    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
    }
    private void Start()
    {
        
        offset = transform.position - player.transform.position;
    }

    // Update is called once per frame
    private void Update()
    {

        transform.position = Vector3.Lerp(transform.position, offset + player.transform.position, smoothing* Time.deltaTime);
    }
}
