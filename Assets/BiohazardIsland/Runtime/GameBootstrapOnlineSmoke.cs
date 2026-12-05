using System;
using System.Collections;
using UnityEngine;

namespace BiohazardIsland
{
    public sealed partial class GameBootstrap
    {
        /// <summary>通过真实账号服务验证创建大厅、加入、断开和快照恢复流程。</summary>
        private IEnumerator OnlineSmokeRoutine(bool host)
        {
            string role = host ? "HOST" : "CLIENT";
            string username = Environment.GetEnvironmentVariable(host ? "BIOHAZARD_SMOKE_HOST_USER" : "BIOHAZARD_SMOKE_CLIENT_USER") ?? string.Empty;
            string password = Environment.GetEnvironmentVariable(host ? "BIOHAZARD_SMOKE_HOST_PASSWORD" : "BIOHAZARD_SMOKE_CLIENT_PASSWORD") ?? string.Empty;
            string lobbyName = Environment.GetEnvironmentVariable("BIOHAZARD_SMOKE_LOBBY") ?? "Online Smoke";
            bool authDone = false;
            onlineServices.Login(username, password, result => authDone = true);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!authDone && Time.realtimeSinceStartup < deadline) yield return null;
            if (!onlineServices.Authenticated)
            {
                Debug.LogError("SMOKE_ONLINE_" + role + "_AUTH_FAILED " + onlineServices.Status);
                Application.Quit(2);
                yield break;
            }
            Debug.Log("SMOKE_ONLINE_" + role + "_AUTH account=" + onlineServices.DisplayName);

            JoinLobbyResponse join = null;
            if (host)
            {
                LobbyData lobby = null;
                bool createDone = false;
                onlineServices.CreateLobby(lobbyName, "127.0.0.1", 7777, result => { lobby = result; createDone = true; });
                deadline = Time.realtimeSinceStartup + 20f;
                while (!createDone && Time.realtimeSinceStartup < deadline) yield return null;
                if (lobby == null)
                {
                    Debug.LogError("SMOKE_ONLINE_HOST_LOBBY_FAILED " + onlineServices.Status);
                    Application.Quit(2);
                    yield break;
                }
                HostOnline(lobby);
                Debug.Log("SMOKE_ONLINE_HOST_LOBBY code=" + lobby.code + " id=" + lobby.id);
            }
            else
            {
                deadline = Time.realtimeSinceStartup + 35f;
                while (join == null && Time.realtimeSinceStartup < deadline)
                {
                    LobbyData[] found = null;
                    bool listed = false;
                    onlineServices.RefreshLobbies(result => { found = result; listed = true; });
                    while (!listed && Time.realtimeSinceStartup < deadline) yield return null;
                    if (found != null)
                    {
                        for (int i = 0; i < found.Length; i++)
                        {
                            if (found[i].name == lobbyName)
                            {
                                bool joinDone = false;
                                onlineServices.JoinLobby(found[i].id, result => { join = result; joinDone = true; });
                                while (!joinDone && Time.realtimeSinceStartup < deadline) yield return null;
                                break;
                            }
                        }
                    }
                    if (join == null) yield return new WaitForSecondsRealtime(0.75f);
                }
                if (join == null)
                {
                    Debug.LogError("SMOKE_ONLINE_CLIENT_JOIN_FAILED " + onlineServices.Status);
                    Application.Quit(2);
                    yield break;
                }
                JoinOnline(join);
            }

            yield return new WaitForSecondsRealtime(6f);
            ChooseSmokeWeapon(host ? (int)WeaponId.Lancer : (int)WeaponId.Scattergun);
            yield return new WaitForSecondsRealtime(5f);
            Debug.Log("SMOKE_ONLINE_" + role + "_NETWORK connected=" + networkManager.IsConnectedClient +
                " players=" + Survivor.Players.Count + " account=" + (Survivor.Local != null ? Survivor.Local.DisplayNameNet.Value.ToString() : "NONE") +
                " peerAccount=" + OnlinePeerName() + " wave=" + (director != null ? director.CurrentWave : -1));
            CaptureOnlineShot(role, "1_online");

            if (!host)
            {
                yield return new WaitForSecondsRealtime(10f);
                int oldKills = Survivor.Local != null ? Survivor.Local.KillsNet.Value : -1;
                int oldLevel = Survivor.Local != null ? Survivor.Local.LevelNet.Value : -1;
                int oldWeapon = Survivor.Local != null ? Survivor.Local.WeaponIndex : -1;
                Debug.Log("SMOKE_ONLINE_CLIENT_DISCONNECT_BEGIN kills=" + oldKills + " level=" + oldLevel + " weapon=" + oldWeapon);
                networkManager.Shutdown();
                yield return new WaitForSecondsRealtime(3f);
                JoinOnline(join);
                yield return new WaitForSecondsRealtime(7f);
                Survivor restored = Survivor.Local;
                Debug.Log("SMOKE_ONLINE_CLIENT_RECONNECT connected=" + networkManager.IsConnectedClient +
                    " players=" + Survivor.Players.Count + " restored=" + (restored != null) +
                    " kills=" + (restored != null ? restored.KillsNet.Value : -1) +
                    " level=" + (restored != null ? restored.LevelNet.Value : -1) +
                    " weapon=" + (restored != null ? restored.WeaponIndex : -1) +
                    " previousKills=" + oldKills + " previousLevel=" + oldLevel + " previousWeapon=" + oldWeapon);
                CaptureOnlineShot(role, "2_reconnect");
            }

            yield return new WaitForSecondsRealtime(host ? 24f : 5f);
            Debug.Log("SMOKE_ONLINE_" + role + "_FINAL players=" + Survivor.Players.Count + " enemies=" + Enemy.All.Count +
                " projectiles=" + Projectile.All.Count + " wave=" + (director != null ? director.CurrentWave : -1) +
                " localAlive=" + (Survivor.Local != null && Survivor.Local.AliveNet.Value));
            if (host) onlineServices.CloseTrackedLobby();
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        private string OnlinePeerName()
        {
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player != null && player != Survivor.Local) return player.DisplayNameNet.Value.ToString();
            }
            return "NONE";
        }

        private void CaptureOnlineShot(string role, string name)
        {
            try
            {
                string folder = System.IO.Path.Combine(Application.dataPath, "..", "Shots");
                System.IO.Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "online_" + role.ToLowerInvariant() + "_" + name + ".png"));
            }
            catch (Exception error) { Debug.LogWarning("SMOKE_ONLINE_SHOT " + error.Message); }
        }
    }
}
