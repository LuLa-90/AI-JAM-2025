using UnityEngine;

public abstract class WalkingPowerUp : MogusPowerup
{
    [SerializeField] private float movementSpeed = 1.5f;
    [SerializeField] private Transform head;
    private float timeSinceLastDirectionChange = 0f;
    [SerializeField] private float directionChangeTreshold = 5f;

    [SerializeField] private Renderer renderer;

    private MaterialPropertyBlock propertyBlock;

    private bool isMoving = true;

    protected override void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
        if (renderer == null)
        {
            return;
        }
        renderer.GetPropertyBlock(propertyBlock, 0);
        propertyBlock.SetColor("_BaseColor", Random.ColorHSV());
        renderer.SetPropertyBlock(propertyBlock, 0);
        SetForward();
    }

    private void Update()
    {
        if (Physics.Raycast(head.position, transform.forward, out _, 0.2f))
        {
            if (timeSinceLastDirectionChange > directionChangeTreshold)
            {
                isMoving = false;
                timeSinceLastDirectionChange += Time.deltaTime;
                return;
            }
            SetForward();
        }
        timeSinceLastDirectionChange += Time.deltaTime;
        if (isMoving)
        {
            transform.position += movementSpeed * Time.deltaTime * transform.forward;
            if (timeSinceLastDirectionChange > directionChangeTreshold)
            {
                SetForward();
            }
        }
    }

    public Vector3 GetRandomDirection()
    {
        return new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
    }

    public void SetForward()
    {
        transform.forward = GetRandomDirection();
        timeSinceLastDirectionChange = 0f;
        isMoving = true;
    }
}
