using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GameFramework
{
	public enum EventExecutionSource : byte
	{
		Action,
		Gimmick,
		AI,
		AILogic,
		Count,
	}

	public struct EventExecutionDesc
	{
		public EventExecutionSource _source;
		public bool _isContinuousEvent;

		public EventExecutionDesc(EventExecutionSource source, bool isContinuousEvent)
		{
			_source = source;
			_isContinuousEvent = isContinuousEvent;
		}
	}

	public enum ValueCompareType
	{
		Equal,
		NotEqual,
		Grater,
		Smaller,
		GraterEqual,
		SmallerEqual,
	}

	public enum ActorDirectionType
	{
		None,
		Left,
		Right,
		Up,
		Down,
		Keep,
		StickInput,
		TargetHorizontal,
		Summoner,
		MoveDirection,
	}

	public enum ActorDirectionGetType
    {
        Forward,
		Backward,
		TargetHorizontal,
		CounterTargetHorizontal,
		Target,
		Down,
		Up,
		RopeAnchor,
		Summoner,
    }

	public enum ActorRotationType
	{
		None,
		Direction,
		MoveDirection,
	}

	public enum ActorMoveInputType
	{
		Direction,
		CounterDirection,
		Input,
	}

	public enum ActorFlipType
	{
		True,
		False,
		Direction,
		Target,
		Keep,
		CounterDirection,
	}

	public enum ActorAttackType
	{
		Attack,
	}

	public enum ActorDefenceResultType
	{
		None,
		Hit,
		Defence,
		Parry,
	}

	public enum ActorPositionType
	{
		Self,
		Target,
		CachedTarget,
		Summoner,
		ContactPoint,
		Waypoint,
		SelfCenter,
		TargetCenter,
	}

	public static class EventRegistryID
	{
		public static readonly string[] RegistryIDNames = new string[]
		{
		"OnAttack",
		"OnDamage",
		"OnDead",
		"OnFrame",
		"OnGround",
		"OnAir",
		"OnAttach",
		"OnDetach",
		"OnBound",
		"OnBoundEnd",
		"OnAttackBlocked",
		"OnUse",
		"OnActive",
		"OnShot",
		"OnAttackSuccess",
		"OnAttackParried",
		};

		public static readonly uint kEventRegistryID_OnAttack = MathEx.ComputeHash(RegistryIDNames[0]);
		public static readonly uint kEventRegistryID_OnDamage = MathEx.ComputeHash(RegistryIDNames[1]);
		public static readonly uint kEventRegistryID_OnDead = MathEx.ComputeHash(RegistryIDNames[2]);
		public static readonly uint kEventRegistryID_OnFrame = MathEx.ComputeHash(RegistryIDNames[3]);
		public static readonly uint kEventRegistryID_OnGround = MathEx.ComputeHash(RegistryIDNames[4]);
		public static readonly uint kEventRegistryID_OnAir = MathEx.ComputeHash(RegistryIDNames[5]);
		public static readonly uint kEventRegistryID_OnAttach = MathEx.ComputeHash(RegistryIDNames[6]);
		public static readonly uint kEventRegistryID_OnDetach = MathEx.ComputeHash(RegistryIDNames[7]);
		public static readonly uint kEventRegistryID_OnBound = MathEx.ComputeHash(RegistryIDNames[8]);
		public static readonly uint kEventRegistryID_OnBoundEnd = MathEx.ComputeHash(RegistryIDNames[9]);
		public static readonly uint kEventRegistryID_OnAttackBlocked = MathEx.ComputeHash(RegistryIDNames[10]);
		public static readonly uint kEventRegistryID_OnUse = MathEx.ComputeHash(RegistryIDNames[11]);
		public static readonly uint kEventRegistryID_OnActive = MathEx.ComputeHash(RegistryIDNames[12]);
		public static readonly uint kEventRegistryID_OnShot = MathEx.ComputeHash(RegistryIDNames[13]);
		public static readonly uint kEventRegistryID_OnAttackSuccess = MathEx.ComputeHash(RegistryIDNames[14]);
		public static readonly uint kEventRegistryID_OnAttackParried = MathEx.ComputeHash(RegistryIDNames[15]);

#if UNITY_EDITOR
		private static readonly Dictionary<uint, string> _idToNameMap = new Dictionary<uint, string>();
		private static readonly Dictionary<string, uint> _nameToIDMap = new Dictionary<string, uint>();

		static EventRegistryID()
		{
			foreach (var name in RegistryIDNames)
			{
				_idToNameMap[MathEx.ComputeHash(name)] = name;
				_nameToIDMap[name] = MathEx.ComputeHash(name);
			}
		}

		public static int GetEventRegistryIndex(uint id)
		{
			for (int i = 0; i < RegistryIDNames.Length; i++)
			{
				if (MathEx.ComputeHash(RegistryIDNames[i]) == id)
					return i;
			}

			return -1;
		}

		public static string GetNameFromRegistryID(uint id)
		{
			return _idToNameMap.TryGetValue(id, out string name) ? name : MathEx.HashToString(id);
		}

		public static uint GetRegistryIDFromName(string name)
		{
			return _nameToIDMap.TryGetValue(name, out uint id) ? id : uint.MaxValue;
		}

		public static int[] GetEventRegistryIndexArray()
		{
			int[] indices = new int[RegistryIDNames.Length];
			for (int i = 0; i < indices.Length; i++)
			{
				indices[i] = i;
			}
			return indices;
		}

		public static uint GetEventRegistryIDByIndex(int index)
		{
			if (index < 0 || index >= RegistryIDNames.Length)
				return uint.MaxValue;

			return MathEx.ComputeHash(RegistryIDNames[index]);
		}
#endif
	}

	public readonly struct ActorID : IEquatable<ActorID>, IComparable<ActorID>
	{
		private readonly uint _value;

		public ActorID(uint value) => _value = value;

		public static implicit operator uint(ActorID id) => id._value;
		public static implicit operator ActorID(uint value) => new ActorID(value);

		public bool IsValid() => _value != Invalid;
		public bool Equals(ActorID other) => _value == other._value;
		public override bool Equals(object obj) => obj is ActorID other && Equals(other);
		public override int GetHashCode() => _value.GetHashCode();
		public int CompareTo(ActorID other) => _value.CompareTo(other._value);

		public static bool operator ==(ActorID left, ActorID right) => left._value == right._value;
		public static bool operator !=(ActorID left, ActorID right) => left._value != right._value;
		public static bool operator <(ActorID left, ActorID right) => left._value < right._value;
		public static bool operator >(ActorID left, ActorID right) => left._value > right._value;
		public static bool operator <=(ActorID left, ActorID right) => left._value <= right._value;
		public static bool operator >=(ActorID left, ActorID right) => left._value >= right._value;

		public static ActorID operator +(ActorID left, ActorID right) => new ActorID(left._value + right._value);
		public static ActorID operator +(ActorID id, uint value) => new ActorID(id._value + value);


		public override string ToString() => _value.ToString();

		public static readonly ActorID Invalid = new ActorID(uint.MaxValue);
	}

	public static class ListExtension
	{
		public static void FastRemove<T>(List<T> list, T actor)
		{
			int index = list.IndexOf(actor);
			if (index < 0)
				return;

			int last = list.Count - 1;
			if (index == last)
			{
				list.RemoveAt(last);
				return;
			}

			list[index] = list[last];
			list.RemoveAt(last);
		}

		public static void AddRangeLight<T>(List<T> list, List<T> collection)
		{
			int originalCount = list.Count;
			int collectionCount = collection.Count;
			if (list.Capacity < originalCount + collectionCount)
				list.Capacity = originalCount + collectionCount;

			for (int i = 0; i < collectionCount; ++i)
			{
				list.Add(collection[i]);
			}
		}
	}

	public static class PhysicsExtension
	{
		public struct HitResult2D
		{
			public Vector2 _closestPoint;
			public Vector2 _point;
			public Vector2 _normal;
			public float _distance;
			public float _fraction;
			public Collider2D _collider;
		}

		public static int AddWorldImpulse(Vector2 centerPosition, float radius, float force)
		{
			Collider2D[] colliders = Physics2D.OverlapCircleAll(centerPosition, radius);
			if (colliders == null || colliders.Length == 0)
				return 0;

			HashSet<Rigidbody2D> rigidbodies = new HashSet<Rigidbody2D>();
			for (int i = 0; i < colliders.Length; i++)
			{
				Collider2D collider = colliders[i];
				if (collider == null)
					continue;

				Rigidbody2D rigidbody = collider.attachedRigidbody;
				if (rigidbody == null || rigidbody.bodyType != RigidbodyType2D.Dynamic)
					continue;

				rigidbodies.Add(rigidbody);
			}

			int affectedBodyCount = 0;
			foreach (Rigidbody2D rigidbody in rigidbodies)
			{
				Vector2 direction = rigidbody.worldCenterOfMass - centerPosition;
				if (direction.sqrMagnitude < Mathf.Epsilon)
					direction = Vector2.up;
				else
					direction.Normalize();

				rigidbody.AddForce(direction * force, ForceMode2D.Impulse);
				affectedBodyCount++;
			}

			return affectedBodyCount;
		}

		public static int OverlapCapsuleToRaycastHit(Vector2 point,Vector2 size,CapsuleDirection2D direction,float angle,ContactFilter2D contactFilter,Collider2D[] colliderResults, HitResult2D[] results)
		{
			if (results == null || results.Length == 0)
				return 0;

			int maxResults = Mathf.Min(results.Length, colliderResults.Length);
			if (maxResults > colliderResults.Length)
			{
				colliderResults = new Collider2D[maxResults];
			}

			int overlapCount = Physics2D.OverlapCapsule(point, size, direction, angle, contactFilter, colliderResults);
			int resultCount = Mathf.Min(overlapCount, results.Length);
			for (int i = 0; i < resultCount; i++)
			{
				results[i] = CreateRaycastHitFromCollider(colliderResults[i], point);
			}

			return resultCount;
		}

		private static HitResult2D CreateRaycastHitFromCollider(Collider2D collider, Vector2 origin)
		{
			if (collider == null)
				return new HitResult2D();

			Vector2 closestPoint = collider.ClosestPoint(origin);
			float distance = Vector2.Distance(origin, closestPoint);
			Vector2 normal = (origin - closestPoint).normalized;
			if (normal.sqrMagnitude < Mathf.Epsilon)
			{
				normal = Vector2.up;
				distance = 0f;
			}

            HitResult2D hit = new HitResult2D();
			
			hit._collider = collider;
			hit._closestPoint = closestPoint;
			hit._point = closestPoint;
			hit._normal = normal;
			hit._distance = distance;
			hit._fraction = distance > 0f ? 1f : 0f;

			return hit;
		}
	}


	[Serializable]
	public struct CustomValueData
	{
#if UNITY_EDITOR
		public string _name;
#endif
		public uint _nameHash;
		public CustomFloat _value;

		public Stat ResolveValue(ActorBase actor, EventExecutionSource source)
		{
			return (Stat)_value.Resolve(actor, source);
		}

		public Stat ResolveValue(ActorBase actor, EventExecutionDesc source)
		{
			return (Stat)_value.Resolve(actor, source);
		}
	}

	[Serializable]
	public struct CustomFloat
	{
		public enum Mode : byte
		{
			Value,
			CustomValue,
			Random,
		}

		public Mode _mode;
		public float _value;
		public uint _customValueNameHash;
		public float _randomMin;
		public float _randomMax;

		public bool HasCustomValue => _mode == Mode.CustomValue;
		public bool HasRandomRange => _mode == Mode.Random;

		public CustomFloat(float value, uint customValueNameHash = 0)
		{
			_mode = customValueNameHash != 0 ? Mode.CustomValue : Mode.Value;
			_value = value;
			_customValueNameHash = customValueNameHash;
			_randomMin = 0f;
			_randomMax = 0f;
		}

		public static CustomFloat FromValue(float value)
		{
			return new CustomFloat(value, 0);
		}

		public static CustomFloat FromCustomValueHash(uint customValueNameHash, float fallbackValue = 0f)
		{
			return new CustomFloat(fallbackValue, customValueNameHash);
		}

		public static CustomFloat FromRandom(float min, float max)
		{
			return new CustomFloat
			{
				_mode = Mode.Random,
				_value = 0f,
				_customValueNameHash = 0,
				_randomMin = min,
				_randomMax = max,
			};
		}

		public float Resolve(ActorBase actor)
        {
            return Resolve(actor, actor != null ? actor.PrimaryEventExecutionSource : EventExecutionSource.Count);
        }

		public float Resolve(ActorBase actor, EventExecutionSource source)
        {
			switch (_mode)
			{
				case Mode.Value:
					return _value;
				case Mode.Random:
					float min = _randomMin;
					float max = _randomMax;

					if (min > max)
					{
						(min, max) = (max, min);
					}

					return UnityEngine.Random.Range(min, max);
				case Mode.CustomValue:
					if (actor == null)
					{
						DebugUtill.Assert(false, $"Actor가 null이라 CustomValue를 Resolve할 수 없습니다. [nameHash: {_customValueNameHash}] [source: {source}]");
						return 0f;
					}

					uint nameHash = _customValueNameHash;
					if (nameHash == 0)
					{
						DebugUtill.Assert(false, "CustomValue Mode인데 _customValueNameHash가 비어 있습니다.");
						return 0f;
					}

					return actor.GetCustomValue(source, nameHash).ToFloat();
				default:
					DebugUtill.Assert(false, $"알 수 없는 CustomFloat Mode입니다. [mode: {_mode}]");
					return _value;
			}
		}

		public float Resolve(ActorBase actor, EventExecutionDesc source)
		{
			return Resolve(actor, source._source);
		}
	}
	[Serializable]
	public struct CustomVector2
	{
		public CustomFloat _x;
		public CustomFloat _y;

		public CustomVector2(float x, float y)
		{
			_x = new CustomFloat(x);
			_y = new CustomFloat(y);
		}

		public CustomVector2(CustomFloat x, CustomFloat y)
		{
			_x = x;
			_y = y;
		}

		public Vector2 Resolve(ActorBase actor)
		{
			return new Vector2(_x.Resolve(actor), _y.Resolve(actor));
		}

		public Vector2 Resolve(ActorBase actor, EventExecutionSource source)
		{
			return new Vector2(_x.Resolve(actor, source), _y.Resolve(actor, source));
		}

		public Vector2 Resolve(ActorBase actor, EventExecutionDesc source)
		{
			return new Vector2(_x.Resolve(actor, source), _y.Resolve(actor, source));
		}
	}
	// 확률, 스텟 등 소수점 정확도에 민감한 수치들을 정확하게 사용하기 위한 고정 소수점 타입
	// 최대 소수점 다섯자리까지 정확히 표현
	[Serializable]
	public struct Stat : IEquatable<Stat>, IComparable<Stat>
	{
		public const long kScale = 100000L;
		public const int kFractionalDigits = 5;

		public static readonly Stat k0 = new Stat(0L);
		public static readonly Stat k1 = new Stat(kScale);
		public static readonly Stat k100 = new Stat(100 * kScale);

		[SerializeField] private long _value;
		public long RawValue => _value;

		private Stat(long rawValue)
		{
			_value = rawValue;
		}

		public static Stat FromDecimal(decimal value)
		{
			decimal scaled = value * kScale;
			long raw = (long)Math.Round(scaled, 0, MidpointRounding.AwayFromZero);
			return new Stat(raw);
		}

		public static bool TryParse(string value, out Stat stat)
		{
			stat = k0;
			if (string.IsNullOrWhiteSpace(value))
				return false;

			if (decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal dec) ||
				decimal.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out dec))
			{
				stat = FromDecimal(dec);
				return true;
			}

			return false;
		}

		public float ToFloat() => (float)RawValue / kScale;
		public double ToDouble() => (double)RawValue / kScale;
		public decimal ToDecimal() => (decimal)RawValue / kScale;

		public override string ToString()
		{
			long absRaw = Math.Abs(RawValue);
			long integerPart = absRaw / kScale;
			long fractionalPart = absRaw % kScale;

			return (RawValue < 0 ? "-" : string.Empty) + integerPart.ToString() + "." + fractionalPart.ToString("D" + kFractionalDigits);
		}

		public bool Equals(Stat other) => RawValue == other.RawValue;
		public override bool Equals(object obj) => obj is Stat other && Equals(other);
		public override int GetHashCode() => RawValue.GetHashCode();
		public int CompareTo(Stat other) => RawValue.CompareTo(other.RawValue);

		public static Stat operator +(Stat left, Stat right) => new Stat(checked(left.RawValue + right.RawValue));
		public static Stat operator -(Stat left, Stat right) => new Stat(checked(left.RawValue - right.RawValue));
		public static Stat operator -(Stat value) => new Stat(checked(-value.RawValue));

		public static Stat operator *(Stat left, Stat right)
		{
			long rawLeft = left.RawValue;
			long rawRight = right.RawValue;
			long scaleDivisor = kScale;
			long gcdLeft = Gcd(Math.Abs(rawLeft), scaleDivisor);

			if (gcdLeft > 1)
			{
				rawLeft /= gcdLeft;
				scaleDivisor /= gcdLeft;
			}

			long gcdRight = Gcd(rawRight, scaleDivisor);

			if (gcdRight > 1)
			{
				rawRight /= gcdRight;
				scaleDivisor /= gcdRight;
			}

			long product = checked(rawLeft * rawRight);
			long scaled = DivideWithRounding(product, scaleDivisor);
			return new Stat(scaled);
		}

		public static Stat operator /(Stat left, Stat right)
		{
			if (right.RawValue == 0)
			{
				return new Stat(0);
			}

			long numerator = left.RawValue;
			long denominator = right.RawValue;
			long gcdDenomScale = Gcd(denominator, kScale);

			if (gcdDenomScale > 1)
			{
				denominator /= gcdDenomScale;
			}

			long scaleFactor = kScale / gcdDenomScale;
			long gcdNumDenom = Gcd(numerator, denominator);

			if (gcdNumDenom > 1)
			{
				numerator /= gcdNumDenom;
				denominator /= gcdNumDenom;
			}

			long scaledNumerator = checked(numerator * scaleFactor);
			long result = DivideWithRounding(scaledNumerator, denominator);

			return new Stat(result);
		}

		public static bool operator ==(Stat left, Stat right) => left.RawValue == right.RawValue;
		public static bool operator !=(Stat left, Stat right) => left.RawValue != right.RawValue;
		public static bool operator <(Stat left, Stat right) => left.RawValue < right.RawValue;
		public static bool operator >(Stat left, Stat right) => left.RawValue > right.RawValue;
		public static bool operator <=(Stat left, Stat right) => left.RawValue <= right.RawValue;
		public static bool operator >=(Stat left, Stat right) => left.RawValue >= right.RawValue;

		public static Stat Min(Stat left, Stat right) => left.RawValue <= right.RawValue ? left : right;
		public static Stat Max(Stat left, Stat right) => left.RawValue >= right.RawValue ? left : right;
		public static Stat Clamp(Stat value, Stat min, Stat max) => Min(Max(value, min), max);

		public static Stat Random(Stat min, Stat max)
		{
			return new Stat(min.RawValue + (long)(UnityEngine.Random.value * (max.RawValue - min.RawValue)));
		}

		public static Stat Random100()
		{
			return new Stat((long)(UnityEngine.Random.value * k100.RawValue));
		}



		private static Stat FromDouble(double value)
		{
			double scaled = value * kScale;
			return new Stat((long)Math.Round(scaled, MidpointRounding.AwayFromZero));
		}

		public static implicit operator Stat(int value) => new Stat(checked(value * kScale));
		public static implicit operator Stat(long value) => new Stat(checked(value * kScale));
		public static explicit operator Stat(float value) => FromDouble(value);
		public static explicit operator Stat(double value) => FromDouble(value);
		public static explicit operator float(Stat stat) => stat.ToFloat();
		public static explicit operator double(Stat stat) => stat.ToDouble();

		private static long DivideWithRounding(long numerator, long denominator)
		{
			if (denominator == 0)
			{
				return 0;
			}

			bool negate = (numerator < 0) ^ (denominator < 0);

			ulong absNumerator = (ulong)Math.Abs(numerator);
			ulong absDenominator = (ulong)Math.Abs(denominator);

			ulong quotient = absNumerator / absDenominator;
			ulong remainder = absNumerator % absDenominator;

			if (remainder != 0 && absDenominator - remainder <= remainder)
			{
				quotient = checked(quotient + 1);
			}

			long result = checked((long)quotient);
			return negate ? -result : result;
		}

		private static long Gcd(long a, long b)
		{
			ulong ua = (ulong)Math.Abs(a);
			ulong ub = (ulong)Math.Abs(b);

			while (ub != 0)
			{
				ulong temp = ua % ub;
				ua = ub;
				ub = temp;
			}

			return (long)ua;
		}
	}

	public class SimplePhysicsBody
	{
		public SimplePhysicsBody()
		{
		}

		public Vector2 _velocity { get; set; } = Vector2.zero;
		public float _friction { get; set; } = 0f;
		public float _airFriction { get; set; } = 0f;


		public void UpdatePhysics(float deltaTime, CharacterPhysicsController.PhysicsState physicsState)
		{
			float friction = 0f;
			switch (physicsState)
			{
				case CharacterPhysicsController.PhysicsState.Ground:
					friction = _friction;
					break;
				case CharacterPhysicsController.PhysicsState.Air:
					friction = _airFriction;
					break;
				default:
					friction = 0f;
					break;
			}

			if (friction > 0f)
			{
				float frictionAmount = friction * deltaTime;
				float speed = _velocity.magnitude;

				if (speed <= frictionAmount)
				{
					_velocity = Vector2.zero;
				}
				else
				{
					float newSpeed = speed - frictionAmount;
					_velocity = _velocity.normalized * newSpeed;
				}
			}
		}
	}

	public class SimplePool<T> where T : class, new()
	{
		public delegate T ObjectFactory();

		private readonly Stack<T> _poolStack = new Stack<T>();
		private readonly ObjectFactory _factory = null;
		private readonly Action<T> _onRelease = null;

		public SimplePool(ObjectFactory factory = null, Action<T> onRelease = null)
		{
			_factory = factory;
			_onRelease = onRelease;
		}

		public T Get()
		{
			if (_poolStack.Count > 0)
				return _poolStack.Pop();
			else
				return _factory == null ? new T() : _factory();
		}

		public void Return(T obj)
		{
			_onRelease?.Invoke(obj);
			_poolStack.Push(obj);
		}
	}

	public class SimpleGameObjectPool<T> where T : Component
	{
		private readonly GameObject _prefab;
		private readonly Stack<T> _poolStack = new Stack<T>();

		public SimpleGameObjectPool(GameObject prefab)
		{
			_prefab = prefab;

#if UNITY_EDITOR
			if (prefab == null)
			{
				DebugUtill.Assert(false, "SimplePool 대상 프리팹 없음!!");
				return;
			}

			if (prefab.GetComponent<T>() == null)
			{
				DebugUtill.Assert(false, $"SimplePool 대상 컴포넌트 없음!! [name: {_prefab.name}]");
				return;
			}
#endif
		}

		public T Get(out bool isCreated)
		{
			if (_poolStack.Count > 0)
			{
				T obj = _poolStack.Pop();
				obj.gameObject.SetActive(true);

				isCreated = false;
				return obj;
			}
			else
			{
				T obj = GameObject.Instantiate(_prefab).GetComponent<T>();

				isCreated = true;
				return obj;
			}
		}

		public void Return(T obj)
		{
			obj.gameObject.SetActive(false);
			_poolStack.Push(obj);
		}
	}

	public class SimpleTimeProgressor
	{
		public enum ValueMode
		{
			Continuous,
			Discrete,
		}

		public float _goalValue{ get; private set; } = 1f;
		public float _currentValue{ get; private set; } = 0f;
		public float _startValue{ get; private set; } = 0f;
		public ValueMode _valueMode{ get; set; } = ValueMode.Continuous;
		
		public bool _isRunning{ get{return _timer._isRunning;}}

		private SimpleTimer _timer = new SimpleTimer();

		public void Start(float goalValue, float currentValue, float duration, ValueMode valueMode)
		{
			_valueMode = valueMode;
			_goalValue = goalValue;
			_currentValue = currentValue;
			_startValue = currentValue;
			_timer.Start(duration);
		}

		public void Stop()
		{
			_timer.Stop();
		}

		public void Update(float deltaTime)
		{
			if (!_timer._isRunning)
				return;

			_timer.Update(deltaTime);

			switch(_valueMode)
			{
				case ValueMode.Continuous:
					_currentValue = Mathf.Lerp(_startValue, _goalValue, _timer._ratio);
					break;
				case ValueMode.Discrete:
					_currentValue = _timer._ratio >= 1f ? _goalValue : _startValue;
					break;
			}
		}
	}

	public class SimpleTimer
	{
		public float _duration{get; private set;} = 0f;
		public float _elapsedTime{get; private set;} = 0f;
		public float _ratio{get{return _duration > 0f ? _elapsedTime / _duration : 1f;}}
		public float _invRatio{get{return 1f - _ratio;}}
		public bool _isRunning{get{return _elapsedTime < _duration;}}

		public void Start(float duration)
		{
			_duration = duration;
			_elapsedTime = 0f;
		}

		public void Stop()
		{
			_elapsedTime = 0f;
			_duration = 0f;
		}

		public void Update(float deltaTime)
		{
			if (!_isRunning)
				return;

			_elapsedTime += deltaTime;
			if (_elapsedTime >= _duration)
				_elapsedTime = _duration;
		}
	}

	public abstract class Singleton<T> where T : class, new()
	{
		private static T _instance = null;
		public static T Instance { get { return _instance ??= new T(); } }
	}

	[DisallowMultipleComponent]
	public abstract class SingletonMonoBehaviour<T> : MonoBehaviour where T : MonoBehaviour
	{
		private static T _instance = null;
		public static T Instance
		{
			get
			{
#if UNITY_EDITOR
				if (_instance == null)
				{
					DebugUtill.Assert(false, $"싱글톤 순서는 보장되어야 한다. [{typeof(T).Name}]");
					return null;
				}
#endif
				return _instance;
			}
		}

		public static T InstanceOrNull => _instance;
		public static bool HasInstance => _instance != null;

		protected virtual void Awake()
		{
#if UNITY_EDITOR
			if (_instance != null && _instance != this)
			{
				DebugUtill.Assert(false, $"싱글톤 인스턴스 중복 생성 [{typeof(T).Name}]");
				return;
			}
#endif

			_instance = this as T;
		}
	}
}