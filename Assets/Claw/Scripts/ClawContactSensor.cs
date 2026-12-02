
using System.Collections.Generic;
using UnityEngine;

public class ClawContactSensor : MonoBehaviour
{
    // 景品ごとの接触数を管理する。
    private readonly Dictionary<Rigidbody, int> touchingPrizes
        = new Dictionary<Rigidbody, int>();

    public bool IsTouchingPrize => touchingPrizes.Count > 0;

    // 現在この爪が接触しているすべての景品を取得する。
    public IEnumerable<Rigidbody> TouchingPrizes
        => touchingPrizes.Keys;

    // 現在触れている景品を1つ取得する。
    public Rigidbody AnyTouchingPrize
    {
        get
        {
            foreach (Rigidbody prize in touchingPrizes.Keys)
            {
                if (prize != null)
                {
                    return prize;
                }
            }

            return null;
        }
    }

    // 指定した景品にこの爪が触れているかを返す。
    public bool IsTouching(Rigidbody prize)
    {
        return prize != null
            && touchingPrizes.ContainsKey(prize);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Rigidbody prize = collision.rigidbody;

        if (prize == null || !prize.CompareTag("Prize"))
            return;

        // 景品ごとの接触数を増やす。
        if (touchingPrizes.ContainsKey(prize))
        {
            touchingPrizes[prize]++;
        }
        else
        {
            touchingPrizes.Add(prize, 1);
        }

        // 爪が接触した景品の回転制限を解除する。
        if ((prize.constraints
            & RigidbodyConstraints.FreezeRotation) != 0)
        {
            prize.constraints &=
                ~RigidbodyConstraints.FreezeRotation;
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        Rigidbody prize = collision.rigidbody;

        if (prize == null
            || !touchingPrizes.ContainsKey(prize))
            return;

        // 景品との接触数を減らす。
        touchingPrizes[prize]--;

        // すべての接触がなくなった場合のみ削除する。
        if (touchingPrizes[prize] <= 0)
        {
            touchingPrizes.Remove(prize);
        }
    }

    private void OnDisable()
    {
        touchingPrizes.Clear();
    }
}
