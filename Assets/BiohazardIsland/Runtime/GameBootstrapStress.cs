using System;
using System.Collections;
using UnityEngine;

namespace BiohazardIsland
{
    public sealed partial class GameBootstrap
    {
        /// <summary>建立真实账号大厅并记录四端波次、胜负、重连、帧率和对象池指标。</summary>
        private IEnumerator StressOnlineRoutine(bool host)
        {
            string role = host ? "HOST" : "CLIENT";
            string username = Environment.GetEnvironmentVariable(host ? "BIOHAZARD_STRESS_HOST_USER" : "BIOHAZARD_STRESS_CLIENT_USER") ?? string.Empty;
            string password = Environment.GetEnvironmentVariable(host ? "BIOHAZARD_STRESS_HOST_PASSWORD" : "BIOHAZARD_STRESS_CLIENT_PASSWORD") ?? string.Empty;
            string lobbyName = Environment.GetEnvironmentVariable("BIOHAZARD_STRESS_LOBBY") ?? "Four Player Stress";
            int duration = 1800;
            string durationArgument = ArgumentValue("stress-seconds");
            if (durationArgument != null) int.TryParse(durationArgument, out duration);
            duration = Mathf.Clamp(duration, 30, 7200);

            bool authDone = false;
            onlineServices.Login(username, password, result => authDone = true);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!authDone && Time.realtimeSinceStartup < deadline) yield return null;
            if (!onlineServices.Authenticated)
            {
                Debug.LogError("STRESS_" + role + "_AUTH_FAILED " + onlineServices.Status);
                Application.Quit(2);
                yield break;
            }

            JoinLobbyResponse join = null;
            if (host)
            {
                LobbyData lobby = null;
                bool done = false;
                onlineServices.CreateLobby(lobbyName, "127.0.0.1", 7777, result => { lobby = result; done = true; });
                while (!done && Time.realtimeSinceStartup < deadline + 20f) yield return null;
                if (lobby == null)
                {
                    Debug.LogError("STRESS_HOST_LOBBY_FAILED " + onlineServices.Status);
                    Application.Quit(2);
                    yield break;
                }
                HostOnline(lobby);
                Debug.Log("STRESS_HOST_LOBBY code=" + lobby.code + " duration=" + duration);
            }
            else
            {
                deadline = Time.realtimeSinceStartup + 60f;
                while (join == null && Time.realtimeSinceStartup < deadline)
                {
                    LobbyData[] lobbies = null;
                    bool listed = false;
                    onlineServices.RefreshLobbies(result => { lobbies = result; listed = true; });
                    while (!listed && Time.realtimeSinceStartup < deadline) yield return null;
                    if (lobbies != null)
                    {
                        for (int i = 0; i < lobbies.Length; i++)
                        {
                            if (lobbies[i].name != lobbyName) continue;
                            bool joined = false;
                            onlineServices.JoinLobby(lobbies[i].id, result => { join = result; joined = true; });
                            while (!joined && Time.realtimeSinceStartup < deadline) yield return null;
                            break;
                        }
                    }
                    if (join == null) yield return new WaitForSecondsRealtime(0.8f);
                }
                if (join == null)
                {
                    Debug.LogError("STRESS_CLIENT_JOIN_FAILED " + onlineServices.Status);
                    Application.Quit(2);
                    yield break;
                }
                JoinOnline(join);
            }

            float started = Time.realtimeSinceStartup;
            float nextProgress = started + 30f;
            float smoothFps = 60f;
            float endedAt = 0f;
            int victories = 0;
            int defeats = 0;
            int bestWave = 0;
            int reconnects = 0;
            bool wasConnected = false;
            RunPhase previousPhase = RunPhase.Intermission;
            while (Time.realtimeSinceStartup - started < duration)
            {
                smoothFps = Mathf.Lerp(smoothFps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.03f);
                bool connected = networkManager.IsHost || networkManager.IsConnectedClient;
                wasConnected |= connected;
                if (director != null && director.IsSpawned)
                {
                    bestWave = Mathf.Max(bestWave, director.CurrentWave);
                    RunPhase phase = director.CurrentPhase;
                    if (phase != previousPhase)
                    {
                        if (phase == RunPhase.Victory) victories++;
                        if (phase == RunPhase.Defeat) defeats++;
                        if (host && (phase == RunPhase.Victory || phase == RunPhase.Defeat)) endedAt = Time.realtimeSinceStartup;
                        previousPhase = phase;
                    }
                    if (host && (phase == RunPhase.Victory || phase == RunPhase.Defeat) && endedAt > 0f && Time.realtimeSinceStartup - endedAt > 5f)
                    {
                        endedAt = 0f;
                        director.RestartRun();
                    }
                }

                if (!host && wasConnected && !connected && Time.realtimeSinceStartup - started < duration - 5f)
                {
                    reconnects++;
                    Debug.LogWarning("STRESS_CLIENT_RECONNECT_ATTEMPT count=" + reconnects);
                    JoinOnline(join);
                    yield return new WaitForSecondsRealtime(5f);
                }

                if (Time.realtimeSinceStartup >= nextProgress)
                {
                    nextProgress += 30f;
                    Survivor local = Survivor.Local;
                    Debug.Log("STRESS_" + role + "_PROGRESS elapsed=" + Mathf.FloorToInt(Time.realtimeSinceStartup - started) +
                        " players=" + Survivor.Players.Count + " wave=" + (director != null ? director.CurrentWave : -1) +
                        " phase=" + (director != null ? director.CurrentPhase.ToString() : "NONE") +
                        " enemies=" + Enemy.All.Count + " projectiles=" + Projectile.All.Count +
                        " alive=" + (local != null && local.AliveNet.Value) +
                        " hp=" + (local != null ? Mathf.CeilToInt(local.Health.Value) : -1) +
                        " level=" + (local != null ? local.LevelNet.Value : -1) +
                        " kills=" + (local != null ? local.KillsNet.Value : -1) +
                        " fps=" + smoothFps.ToString("F1") + " wins=" + victories + " losses=" + defeats);
                }
                yield return null;
            }

            Debug.Log("STRESS_" + role + "_COMPLETE duration=" + duration + " bestWave=" + bestWave +
                " victories=" + victories + " defeats=" + defeats + " reconnects=" + reconnects +
                " players=" + Survivor.Players.Count + " fps=" + smoothFps.ToString("F1") +
                " poolCreated=" + (projectilePool != null ? projectilePool.CreatedCount : -1) +
                " poolReused=" + (projectilePool != null ? projectilePool.ReusedCount : -1));
            if (host) onlineServices.CloseTrackedLobby();
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(victories > 0 ? 0 : 3);
        }
    }
}
