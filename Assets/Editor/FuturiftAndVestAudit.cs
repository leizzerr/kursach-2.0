using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using EvaVr.Haptics;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;

public static class FuturiftAndVestAudit
{
    [Serializable] private class Envelope { public Submit[] Submit; }
    [Serializable] private class Submit { public string Type; public string Key; public Frame Frame; }
    [Serializable] private class Frame { public string Position; public Dot[] DotPoints; public int DurationMillis; }
    [Serializable] private class Dot { public int index; public int intensity; }

    public static void Run()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        receiver.Client.ReceiveTimeout = 2000;
        var endpoint = (IPEndPoint)receiver.Client.LocalEndPoint;
        var controller = new FutuRiftController(new UdpPortSender(new UdpOptions
        {
            ip = endpoint.Address.ToString(), port = endpoint.Port
        }));
        IPEndPoint origin = null;
        controller.Start();
        try
        {
            var packet = receiver.Receive(ref origin);
            Verify(packet, 0f, 0f);
            controller.Pitch = -2.5f;
            controller.Roll = 1.25f;
            Verify(receiver.Receive(ref origin), -2.5f, 1.25f);
            controller.Pitch = controller.Roll = 0f;
            Verify(receiver.Receive(ref origin), 0f, 0f);
        }
        finally { controller.Stop(); }

        var buildPacket = typeof(BhapticsFeedback).GetMethod("BuildPacket", BindingFlags.Static | BindingFlags.NonPublic);
        var events = typeof(HapticEvents).GetFields(BindingFlags.Public | BindingFlags.Static);
        if (events.Length != 12) throw new Exception("Expected exactly 12 vest effects");
        var keys = new System.Collections.Generic.HashSet<string>();
        foreach (var effect in events)
        {
            string body = (string)buildPacket.Invoke(null, new[] { effect.GetRawConstantValue() });
            var items = JsonUtility.FromJson<Envelope>(body).Submit;
            if (items == null || items.Length == 0) throw new Exception("Missing packet for " + effect.Name);
            foreach (var item in items)
            {
                if (item.Type != "frame" || !keys.Add(item.Key) ||
                    (item.Frame.Position != "VestFront" && item.Frame.Position != "VestBack") ||
                    item.Frame.DurationMillis < 20 || item.Frame.DurationMillis > 1000 ||
                    item.Frame.DotPoints.Length == 0)
                    throw new Exception("Invalid frame for " + effect.Name);
                foreach (var dot in item.Frame.DotPoints)
                    if (dot.index < 0 || dot.index > 15 || dot.intensity <= 0 || dot.intensity > 100)
                        throw new Exception("Invalid motor data for " + effect.Name);
            }
        }
        Debug.Log("HARDWARE AUDIT PASSED: loopback Futurift UDP and 12 distinct bHaptics effects");
    }

    private static void Verify(byte[] packet, float pitch, float roll)
    {
        if (packet.Length != 33 || packet[0] != 255 || Array.IndexOf(packet, (byte)254) < 0)
            throw new Exception("Invalid Futurift frame");
        var angles = new byte[8];
        for (int output = 0, input = 4; output < angles.Length; output++, input++)
            angles[output] = packet[input] == 253 ? (byte)(253 + packet[++input]) : packet[input];
        if (BitConverter.ToSingle(angles, 0) != pitch || BitConverter.ToSingle(angles, 4) != roll)
            throw new Exception("Unexpected Futurift tilt values");
    }
}
