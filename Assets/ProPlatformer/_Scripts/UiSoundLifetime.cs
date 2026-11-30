using System.Collections;
using UnityEngine;

namespace Myd.Platform
{
    internal sealed class UiSoundLifetime : MonoBehaviour
    {
        private IEnumerator Start()
        {
            var source = GetComponent<AudioSource>();
            yield return new WaitForSecondsRealtime(source.clip.length + .1f);
            Destroy(gameObject);
        }
    }
}
