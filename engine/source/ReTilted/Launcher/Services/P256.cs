using System;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;

namespace ReTilted.Launcher.Services;

public static class P256
{
	private static readonly BigInteger P = Hex("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");

	private static readonly BigInteger A = P - 3;

	private static readonly BigInteger B = Hex("5AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B");

	private static readonly BigInteger N = Hex("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");

	private static readonly (BigInteger X, BigInteger Y) G = (X: Hex("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296"), Y: Hex("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5"));

	private static readonly byte[] SpkiHeader = Convert.FromHexString("3059301306072A8648CE3D020106082A8648CE3D030107034200");

	public static bool Verify(byte[] subjectPublicKeyInfo, byte[] data, byte[] signature)
	{
		try
		{
			if (signature.Length != 64 || subjectPublicKeyInfo.Length != SpkiHeader.Length + 65 || !((ReadOnlySpan<byte>)subjectPublicKeyInfo.AsSpan(0, SpkiHeader.Length)).SequenceEqual((ReadOnlySpan<byte>)SpkiHeader) || subjectPublicKeyInfo[SpkiHeader.Length] != 4)
			{
				return false;
			}
			(BigInteger, BigInteger) point = (Unsigned(subjectPublicKeyInfo.AsSpan(SpkiHeader.Length + 1, 32)), Unsigned(subjectPublicKeyInfo.AsSpan(SpkiHeader.Length + 33, 32)));
			if (!OnCurve(point))
			{
				return false;
			}
			BigInteger bigInteger = Unsigned(signature.AsSpan(0, 32));
			BigInteger bigInteger2 = Unsigned(signature.AsSpan(32, 32));
			if (bigInteger <= 0L || bigInteger >= N || bigInteger2 <= 0L || bigInteger2 >= N)
			{
				return false;
			}
			BigInteger bigInteger3 = Unsigned(SHA256.HashData(data));
			BigInteger bigInteger4 = BigInteger.ModPow(bigInteger2, N - 2, N);
			BigInteger scalar = bigInteger3 * bigInteger4 % N;
			BigInteger scalar2 = bigInteger * bigInteger4 % N;
			(BigInteger, BigInteger)? tuple = Add(Multiply(G, scalar), Multiply(point, scalar2));
			return tuple.HasValue && tuple.GetValueOrDefault().Item1 % N == bigInteger;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static BigInteger Hex(string hex)
	{
		return BigInteger.Parse("0" + hex, NumberStyles.HexNumber);
	}

	private static BigInteger Unsigned(ReadOnlySpan<byte> bigEndian)
	{
		return new BigInteger(bigEndian, isUnsigned: true, isBigEndian: true);
	}

	private static BigInteger Mod(BigInteger value)
	{
		return (value % P + P) % P;
	}

	private static BigInteger Inverse(BigInteger value)
	{
		return BigInteger.ModPow(Mod(value), P - 2, P);
	}

	private static bool OnCurve((BigInteger X, BigInteger Y) point)
	{
		if (point.X >= 0L && point.X < P && point.Y >= 0L && point.Y < P)
		{
			return Mod(point.Y * point.Y - (point.X * point.X * point.X + A * point.X + B)) == 0L;
		}
		return false;
	}

	private static (BigInteger X, BigInteger Y)? Add((BigInteger X, BigInteger Y)? first, (BigInteger X, BigInteger Y)? second)
	{
		if (first.HasValue)
		{
			(BigInteger, BigInteger) valueOrDefault = first.GetValueOrDefault();
			if (second.HasValue)
			{
				(BigInteger, BigInteger) valueOrDefault2 = second.GetValueOrDefault();
				BigInteger bigInteger;
				if (valueOrDefault.Item1 == valueOrDefault2.Item1)
				{
					if (Mod(valueOrDefault.Item2 + valueOrDefault2.Item2) == 0L)
					{
						return null;
					}
					bigInteger = Mod(3 * valueOrDefault.Item1 * valueOrDefault.Item1 + A) * Inverse(2 * valueOrDefault.Item2) % P;
				}
				else
				{
					bigInteger = Mod(valueOrDefault2.Item2 - valueOrDefault.Item2) * Inverse(valueOrDefault2.Item1 - valueOrDefault.Item1) % P;
				}
				BigInteger bigInteger2 = Mod(bigInteger * bigInteger - valueOrDefault.Item1 - valueOrDefault2.Item1);
				return (bigInteger2, Mod(bigInteger * (valueOrDefault.Item1 - bigInteger2) - valueOrDefault.Item2));
			}
			return first;
		}
		return second;
	}

	private static (BigInteger X, BigInteger Y)? Multiply((BigInteger X, BigInteger Y) point, BigInteger scalar)
	{
		(BigInteger, BigInteger)? tuple = null;
		(BigInteger, BigInteger)? tuple2 = point;
		while (scalar > 0L)
		{
			if (!scalar.IsEven)
			{
				tuple = Add(tuple, tuple2);
			}
			tuple2 = Add(tuple2, tuple2);
			scalar >>= 1;
		}
		return tuple;
	}
}
