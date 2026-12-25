using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;


namespace UltrakillSandevistan;

public partial class SandevistanPlugin
{
	private void SetupAudio()
	{
		_audio = ((Component)this).gameObject.AddComponent<AudioSource>();
		_audio.playOnAwake = false;
		_audio.spatialBlend = 0f;
		_audio.ignoreListenerPause = false;
		_activeAudio = ((Component)this).gameObject.AddComponent<AudioSource>();
		_activeAudio.playOnAwake = false;
		_activeAudio.loop = true;
		_activeAudio.spatialBlend = 0f;
		_activeAudio.ignoreListenerPause = false;
		_startClip = LoadWavAsset("sandevistan_start.wav", "SandevistanStart");
		_activeClip = LoadWavAsset("sandevistan_active.wav", "SandevistanActive");
		_endClip = LoadWavAsset("sandevistan_end.wav", "SandevistanEnd");
		_cyberpsychosisClip = LoadWavAsset("cyberpsichosis.wav", "Cyberpsychosis");
		if (_cyberpsychosisClip != null)
		{
			Logger.LogInfo("Cyberpsychosis audio loaded (" + (_cyberpsychosisChance.Value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "% activation chance).");
		}
		if ((Object)(object)_startClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_start.wav unavailable; using synthesized activation audio.");
			_startClip = SynthStartClip();
		}
		if ((Object)(object)_activeClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_active.wav unavailable; using synthesized active ambience.");
			_activeClip = SynthActiveClip();
		}
		if ((Object)(object)_endClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_end.wav unavailable; using synthesized deactivation audio.");
			_endClip = SynthEndClip();
		}
	}

	private AudioClip LoadWavAsset(string fileName, string clipName)
	{
		byte[] data = ReadWavBytes(fileName);
		if (data == null)
		{
			return null;
		}
		AudioClip clip = DecodeWav(data, clipName);
		if (clip == null)
		{
			Logger.LogWarning("Could not decode WAV asset: " + fileName + ". Using synthesized fallback.");
		}
		return clip;
	}

	private byte[] ReadWavBytes(string fileName)
	{
		try
		{
			string directoryName = Path.GetDirectoryName(((BaseUnityPlugin)this).Info.Location);
			if (string.IsNullOrEmpty(directoryName))
			{
				Logger.LogWarning("Could not resolve the plugin directory for audio asset " + fileName + ".");
				return null;
			}

			string[] candidates =
			{
				Path.Combine(directoryName, fileName),
				Path.Combine(directoryName, "assets", fileName)
			};
			bool found = false;
			foreach (string path in candidates)
			{
				if (!File.Exists(path))
				{
					continue;
				}

				found = true;
				byte[] data = File.ReadAllBytes(path);
				if (IsGitLfsPointer(data))
				{
					Logger.LogError("Audio asset is a Git LFS pointer instead of WAV data: " + path + ". Restore the real audio file before installing the mod.");
					continue;
				}
				if (data.Length < 12 ||
					Encoding.ASCII.GetString(data, 0, 4) != "RIFF" ||
					Encoding.ASCII.GetString(data, 8, 4) != "WAVE")
				{
					Logger.LogWarning("Audio asset is not a RIFF/WAVE file: " + path);
					continue;
				}
				Logger.LogInfo("Loaded audio asset: " + path);
				return data;
			}

			if (!found)
			{
				Logger.LogWarning("Audio asset not found next to the plugin or in its assets directory: " + fileName);
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not read audio asset " + fileName + ": " + exception.Message);
		}
		return null;
	}

	private static bool IsGitLfsPointer(byte[] data)
	{
		const string marker = "version https://git-lfs.github.com/spec/v1";
		return data != null && data.Length >= marker.Length &&
			Encoding.ASCII.GetString(data, 0, marker.Length) == marker;
	}

	private void DestroyAudioClips()
	{
		if (_startClip != null)
		{
			UnityEngine.Object.Destroy(_startClip);
			_startClip = null;
		}
		if (_activeClip != null)
		{
			UnityEngine.Object.Destroy(_activeClip);
			_activeClip = null;
		}
		if (_endClip != null)
		{
			UnityEngine.Object.Destroy(_endClip);
			_endClip = null;
		}
		if (_cyberpsychosisClip != null)
		{
			UnityEngine.Object.Destroy(_cyberpsychosisClip);
			_cyberpsychosisClip = null;
		}
	}

	private void PlaySfx(AudioClip clip)
	{
		if ((Object)(object)_audio != (Object)null && (Object)(object)clip != (Object)null)
		{
			_audio.PlayOneShot(clip, _sfxVolume.Value);
		}
	}

	private AudioClip DecodeWav(byte[] data, string clipName)
	{
		try
		{
			if (data == null || data.Length < 44 ||
				Encoding.ASCII.GetString(data, 0, 4) != "RIFF" ||
				Encoding.ASCII.GetString(data, 8, 4) != "WAVE")
			{
				return null;
			}

			int audioFormat = 0;
			int channels = 0;
			int sampleRate = 0;
			int bitsPerSample = 0;
			int dataOffset = -1;
			int dataLength = 0;
			int chunkOffset = 12;
			while (chunkOffset <= data.Length - 8)
			{
				string chunkId = Encoding.ASCII.GetString(data, chunkOffset, 4);
				int chunkSize = BitConverter.ToInt32(data, chunkOffset + 4);
				int chunkDataOffset = chunkOffset + 8;
				if (chunkSize < 0 || chunkSize > data.Length - chunkDataOffset)
				{
					return null;
				}

				if (chunkId == "fmt ")
				{
					if (chunkSize < 16)
					{
						return null;
					}
					audioFormat = BitConverter.ToUInt16(data, chunkDataOffset);
					channels = BitConverter.ToUInt16(data, chunkDataOffset + 2);
					sampleRate = BitConverter.ToInt32(data, chunkDataOffset + 4);
					bitsPerSample = BitConverter.ToUInt16(data, chunkDataOffset + 14);
					if (audioFormat == 0xFFFE && chunkSize >= 40)
					{
						audioFormat = BitConverter.ToUInt16(data, chunkDataOffset + 24);
					}
				}
				else if (chunkId == "data" && dataOffset < 0)
				{
					dataOffset = chunkDataOffset;
					dataLength = chunkSize;
				}

				chunkOffset = chunkDataOffset + chunkSize + (chunkSize & 1);
			}

			bool integerPcm = audioFormat == 1 &&
				(bitsPerSample == 8 || bitsPerSample == 16 || bitsPerSample == 24 || bitsPerSample == 32);
			bool floatPcm = audioFormat == 3 && bitsPerSample == 32;
			if ((!integerPcm && !floatPcm) || channels < 1 || channels > 8 ||
				sampleRate < 8000 || sampleRate > 384000 || dataOffset < 0 || dataLength <= 0)
			{
				return null;
			}

			int bytesPerSample = bitsPerSample / 8;
			int frameSize = bytesPerSample * channels;
			if (frameSize <= 0 || dataLength % frameSize != 0)
			{
				return null;
			}

			int sampleCount = dataLength / bytesPerSample;
			int frameCount = sampleCount / channels;
			float[] samples = new float[sampleCount];
			for (int i = 0; i < sampleCount; i++)
			{
				int offset = dataOffset + i * bytesPerSample;
				float sample;
				if (floatPcm)
				{
					sample = BitConverter.ToSingle(data, offset);
					if (float.IsNaN(sample) || float.IsInfinity(sample))
					{
						sample = 0f;
					}
				}
				else if (bitsPerSample == 8)
				{
					sample = (data[offset] - 128) / 128f;
				}
				else if (bitsPerSample == 16)
				{
					sample = BitConverter.ToInt16(data, offset) / 32768f;
				}
				else if (bitsPerSample == 24)
				{
					int value = data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16);
					if ((value & 0x800000) != 0)
					{
						value |= unchecked((int)0xFF000000);
					}
					sample = value / 8388608f;
				}
				else
				{
					sample = BitConverter.ToInt32(data, offset) / 2147483648f;
				}
				samples[i] = Mathf.Clamp(sample, -1f, 1f);
			}

			AudioClip clip = AudioClip.Create(clipName, frameCount, channels, sampleRate, false);
			if (clip == null || !clip.SetData(samples, 0))
			{
				if (clip != null)
				{
					UnityEngine.Object.Destroy(clip);
				}
				return null;
			}
			return clip;
		}
		catch (Exception exception)
		{
			Logger.LogWarning("WAV decoding failed for " + clipName + ": " + exception.Message);
			return null;
		}
	}

	private static AudioClip SynthStartClip()
	{
		int num = 52920;
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = Mathf.Sin((float)i * 0.1f) * 0.1f * Mathf.Exp((float)(-i) / (float)num);
		}
		AudioClip val = AudioClip.Create("SandevistanStart", num, 1, 44100, false);
		val.SetData(array, 0);
		return val;
	}

	private static AudioClip SynthEndClip()
	{
		int num = 35280;
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = Mathf.Cos((float)i * 0.1f) * 0.1f * Mathf.Exp((float)(-i) / (float)num);
		}
		AudioClip val = AudioClip.Create("SandevistanEnd", num, 1, 44100, false);
		val.SetData(array, 0);
		return val;
	}

	private static AudioClip SynthActiveClip()
	{
		int sampleCount = 44100;
		float[] samples = new float[sampleCount];
		for (int i = 0; i < sampleCount; i++)
		{
			float t = i / 44100f;
			float pulse = Mathf.Sin(t * Mathf.PI * 2f * 46f) * 0.018f;
			float overtone = Mathf.Sin(t * Mathf.PI * 2f * 92f) * 0.008f;
			samples[i] = Mathf.Clamp(pulse + overtone, -0.12f, 0.12f);
		}
		AudioClip clip = AudioClip.Create("SandevistanActive", sampleCount, 1, 44100, false);
		clip.SetData(samples, 0);
		clip.name = "SandevistanActive";
		return clip;
	}

}
