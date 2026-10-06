using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float speed = 6f;
    private Rigidbody rb;
    private Animator anim;
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        anim = GetComponent<Animator>();
        if (anim == null) anim = GetComponentInChildren<Animator>(true);  // 【P2.5-④】Animator 已搬到模型根
    }
    private void FixedUpdate()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        move(h, v);
        turn();
        Anima(h,v);
    }
    void move(float h, float v)
    {

        Vector3 movev3 = new Vector3(h, 0, v);
        float moveSpeed = speed * BuffRuntime.Player.speedMul;
        movev3 = movev3.normalized * moveSpeed * Time.deltaTime;
        rb.MovePosition(transform.position + movev3);
    }
    void turn()
    {
        Ray camray = Camera.main.ScreenPointToRay(Input.mousePosition);
        int floorlay = LayerMask.GetMask("floor");
        RaycastHit floorhit;
        bool istouch =  Physics.Raycast(camray,out floorhit,100,floorlay);
        if (istouch)
        {
            Vector3 v3 = floorhit.point - transform.position;
            v3.y = 0;
            Quaternion quaternion = Quaternion.LookRotation(v3);
            rb.MoveRotation(quaternion);
        }
    }
     void Anima(float h, float v)
    {
        bool isw = false;
        if (h != 0|| v!=0)
        {
            isw = true;
            
        }
        if (anim != null) anim.SetBool("walk", isw);
    }
}
