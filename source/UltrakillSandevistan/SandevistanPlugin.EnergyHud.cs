using UnityEngine;
using UnityEngine.UI;

namespace UltrakillSandevistan;

public partial class SandevistanPlugin
{
	private HealthBar _energyBarHealthBar;
	private Slider _energyBarSource;
	private Slider _energyBarSlider;
	private Graphic _energyBarFill;
	private float _nextEnergyBarScan;

	private void UpdateEnergyBarHud()
	{
		if (_energyBarSource != null && !_energyBarSource.gameObject.activeInHierarchy)
		{
			Slider replacement = FindActiveHealthSlider();
			if (replacement == null)
			{
				// Whole HUD canvas hidden (menus/cutscenes); the clone follows it.
				return;
			}
			if (replacement != _energyBarSource)
			{
				DestroyEnergyBarHud();
			}
		}
		if (_energyBarSlider == null)
		{
			if (!TryCreateEnergyBarHud())
			{
				return;
			}
		}

		float capacity = _maxEnergySeconds.Value > 0f ? _maxEnergySeconds.Value : 6f;
		float pct = Mathf.Clamp01(_energyRemaining / capacity);
		_energyBarSlider.value = pct;
		if (_energyBarFill != null)
		{
			_energyBarFill.color = pct > 0.5f
				? new Color(0.2f, 0.85f, 1f, 1f)
				: (pct > 0.25f ? new Color(1f, 0.75f, 0.1f, 1f) : new Color(1f, 0.15f, 0.2f, 1f));
		}
	}

	private Slider FindActiveHealthSlider()
	{
		if (_energyBarHealthBar == null)
		{
			_energyBarHealthBar = UnityEngine.Object.FindObjectOfType<HealthBar>();
		}
		if (_energyBarHealthBar == null || _energyBarHealthBar.hpSliders == null)
		{
			return null;
		}
		foreach (Slider slider in _energyBarHealthBar.hpSliders)
		{
			if (slider != null && slider.gameObject.activeInHierarchy)
			{
				return slider;
			}
		}
		return null;
	}

	private bool TryCreateEnergyBarHud()
	{
		if (Time.unscaledTime < _nextEnergyBarScan)
		{
			return false;
		}
		_nextEnergyBarScan = Time.unscaledTime + 0.25f;

		Slider source = FindActiveHealthSlider();
		if (source == null)
		{
			return false;
		}

		GameObject clone = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
		clone.name = "SandevistanEnergyBar";
		RectTransform sourceRect = source.GetComponent<RectTransform>();
		RectTransform cloneRect = clone.GetComponent<RectTransform>();
		if (sourceRect != null && cloneRect != null)
		{
			cloneRect.anchoredPosition = sourceRect.anchoredPosition +
				new Vector2(0f, Mathf.Max(sourceRect.rect.height, 12f) + 6f);
		}

		Slider slider = clone.GetComponent<Slider>();
		if (slider == null)
		{
			UnityEngine.Object.Destroy(clone);
			return false;
		}
		slider.minValue = 0f;
		slider.maxValue = 1f;
		slider.wholeNumbers = false;
		slider.interactable = false;
		slider.transition = Selectable.Transition.None;
		foreach (Graphic graphic in clone.GetComponentsInChildren<Graphic>(true))
		{
			graphic.raycastTarget = false;
		}

		_energyBarSource = source;
		_energyBarSlider = slider;
		_energyBarFill = slider.fillRect != null ? slider.fillRect.GetComponent<Graphic>() : null;
		slider.value = 0f;
		return true;
	}

	private void DestroyEnergyBarHud()
	{
		if (_energyBarSlider != null)
		{
			UnityEngine.Object.Destroy(_energyBarSlider.gameObject);
		}
		_energyBarSlider = null;
		_energyBarSource = null;
		_energyBarFill = null;
		_energyBarHealthBar = null;
		_nextEnergyBarScan = 0f;
	}
}
