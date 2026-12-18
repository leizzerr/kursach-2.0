using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EvaVr.Combat;
using UnityEngine;

namespace EvaVr.Haptics
{
    /// <summary>Plays short vest pulses using the local Windows bHaptics Player.</summary>
    public sealed class BhapticsFeedback : MonoBehaviour, IHapticFeedback
    {
        private static readonly Uri PlayerEndpoint = new Uri(
            "ws://127.0.0.1:15881/v2/feedbacks?app_id=iron.seraph&app_name=Iron%20Seraph");
        private ClientWebSocket socket;
        private CancellationTokenSource lifetime;
        private float retryAt;
        private bool sending;
        private string pendingPacket;
        private float pendingUntil;
        private bool warned;

        internal static IHapticFeedback Resolve(MonoBehaviour explicitFeedback, Component owner)
        {
            if (explicitFeedback is IHapticFeedback existing) return existing;
            if (Application.platform != RuntimePlatform.WindowsPlayer) return null;
            var mech = owner.GetComponentInParent<MechHealth>();
            if (mech == null) return null;
            return mech.GetComponent<BhapticsFeedback>() ?? mech.gameObject.AddComponent<BhapticsFeedback>();
        }

        private void OnEnable()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            lifetime = new CancellationTokenSource();
            retryAt = 0f;
        }

        private void Update()
        {
            if (pendingPacket != null && !sending)
            {
                string packet = pendingPacket;
                pendingPacket = null;
                if (Application.isFocused && Time.unscaledTime <= pendingUntil) _ = Send(packet);
            }
            if (lifetime == null || Time.unscaledTime < retryAt || socket != null) return;
            retryAt = Time.unscaledTime + 4f;
            _ = Connect(lifetime.Token);
        }

        private async Task Connect(CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var connection = new ClientWebSocket();
            socket = connection;
            try
            {
                await connection.ConnectAsync(PlayerEndpoint, timeout.Token);
                if (token.IsCancellationRequested) return;
                warned = false;
                Debug.Log("[bHaptics] Connected to Player. Check vest pairing in Player.");
                var buffer = new ArraySegment<byte>(new byte[4096]);
                while (!token.IsCancellationRequested && connection.State == WebSocketState.Open)
                {
                    var reply = await connection.ReceiveAsync(buffer, token);
                    if (reply.MessageType == WebSocketMessageType.Close) break;
                }
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested && !warned)
                {
                    warned = true;
                    Debug.LogWarning("[bHaptics] Player unavailable: " + exception.Message);
                }
            }
            finally
            {
                if (ReferenceEquals(socket, connection))
                {
                    socket = null;
                    retryAt = Time.unscaledTime + 4f;
                }
                connection.Dispose();
            }
        }

        public void Play(string eventKey)
        {
            if (!Application.isFocused || socket?.State != WebSocketState.Open) return;
            string packet = BuildPacket(eventKey);
            if (packet == null) return;
            if (sending)
            {
                pendingPacket = packet;
                pendingUntil = Time.unscaledTime + .12f;
            }
            else
            {
                pendingPacket = null;
                _ = Send(packet);
            }
        }

        internal static string BuildPacket(string eventKey)
        {
            // Use separate rows/columns rather than adjacent positions that share a motor on Air.
            return eventKey switch
            {
                HapticEvents.Footstep => Frame("step", "VestBack", 80, 18, 12, 15),
                HapticEvents.SprintStep => Frame("sprint_step", "VestBack", 110, 30, 8, 11, 13, 14),
                HapticEvents.AttackWarning => Frame("warning", "VestFront", 280, 24, 0, 3),
                HapticEvents.WeaponRecoilHands => Frame("spear", "VestBack", 115, 40, 4, 5, 6, 7),
                HapticEvents.CoreHit => Frame("core_hit", "VestFront", 145, 52, 5, 6),
                HapticEvents.HitChest => Frame("hit_chest", "VestFront", 180, 62, 5, 6, 12, 15),
                HapticEvents.HitHead => Frame("hit_high", "VestFront", 150, 57, 0, 1, 2, 3),
                HapticEvents.AtFieldBlock => Frame("block", "VestFront", 115, 36, 4, 7, 9, 10),
                HapticEvents.Parry => Frame("parry", "VestFront", 100, 54, 4, 5, 6, 7, 8, 11),
                HapticEvents.Ultimate => Envelope(
                    Pulse("ultimate_front", "VestFront", 270, 72, 0, 1, 2, 3, 12, 13, 14, 15),
                    Pulse("ultimate_back", "VestBack", 320, 53, 4, 7, 13, 14)),
                HapticEvents.Victory => Frame("victory", "VestBack", 520, 28, 1, 2, 12, 15),
                HapticEvents.Defeat => Envelope(
                    Pulse("defeat_front", "VestFront", 470, 43, 9, 10),
                    Pulse("defeat_back", "VestBack", 670, 25, 12, 13, 14, 15)),
                _ => null
            };
        }

        public void Stop(string eventKey)
        {
            // These short effects expire automatically and do not loop.
        }

        private static string Frame(string key, string position, int duration, int intensity, params int[] motors)
            => Envelope(Pulse(key, position, duration, intensity, motors));

        private static string Envelope(params string[] pulses)
            => "{\"Submit\":[" + string.Join(",", pulses) + "]}";

        private static string Pulse(string key, string position, int duration, int intensity, params int[] motors)
        {
            var points = Array.ConvertAll(motors, index => $"{{\"index\":{index},\"intensity\":{intensity}}}");
            return $"{{\"Type\":\"frame\",\"Key\":\"iron_seraph_{key}\",\"Frame\":{{"
                + $"\"Position\":\"{position}\",\"PathPoints\":[],\"DotPoints\":[{string.Join(",", points)}],"
                + $"\"DurationMillis\":{duration}}}}}";
        }

        private async Task Send(string packet)
        {
            if (sending || lifetime == null || socket?.State != WebSocketState.Open) return;
            var connection = socket;
            var token = lifetime.Token;
            sending = true;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMilliseconds(500));
                await connection.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(packet)),
                    WebSocketMessageType.Text, true, timeout.Token);
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogWarning("[bHaptics] Send failed: " + exception.Message);
                    connection.Abort();
                }
            }
            finally { sending = false; }
        }

        private void OnDisable()
        {
            socket = null;
            pendingPacket = null;
            lifetime?.Cancel();
            lifetime?.Dispose();
            lifetime = null;
        }
    }
}
