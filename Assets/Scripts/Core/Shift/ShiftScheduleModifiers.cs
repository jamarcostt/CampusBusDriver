namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Modificadores de jugabilidad en función de la franja horaria del turno (diurno vs tarde/noche).
    /// </summary>
    public readonly struct ShiftScheduleModifiers
    {
        public const int EveningStartHour = 17;

        public const double DayPassengerDemandMultiplier = 1.045;
        public const double NightPassengerDemandMultiplier = 0.95;

        public const double DayTrafficDensityMultiplier = 1.05;
        public const double NightTrafficDensityMultiplier = 0.95;

        public const double DayPedestrianActivityMultiplier = 1.05;
        public const double NightPedestrianActivityMultiplier = 0.95;

        public bool IsEveningOrNight { get; }
        public double PassengerDemandMultiplier { get; }
        public double TrafficDensityMultiplier { get; }
        public double PedestrianActivityMultiplier { get; }

        public ShiftScheduleModifiers(
            bool isEveningOrNight,
            double passengerDemandMultiplier,
            double trafficDensityMultiplier,
            double pedestrianActivityMultiplier)
        {
            IsEveningOrNight = isEveningOrNight;
            PassengerDemandMultiplier = passengerDemandMultiplier;
            TrafficDensityMultiplier = trafficDensityMultiplier;
            PedestrianActivityMultiplier = pedestrianActivityMultiplier;
        }

        public static ShiftScheduleModifiers ForSchedule(ShiftSchedule schedule) =>
            ForStartHour(schedule.Start.Hours);

        public static ShiftScheduleModifiers ForStartHour(int startHour)
        {
            bool isEveningOrNight = startHour >= EveningStartHour;
            if (isEveningOrNight)
            {
                return new ShiftScheduleModifiers(
                    isEveningOrNight: true,
                    passengerDemandMultiplier: NightPassengerDemandMultiplier,
                    trafficDensityMultiplier: NightTrafficDensityMultiplier,
                    pedestrianActivityMultiplier: NightPedestrianActivityMultiplier);
            }

            return new ShiftScheduleModifiers(
                isEveningOrNight: false,
                passengerDemandMultiplier: DayPassengerDemandMultiplier,
                trafficDensityMultiplier: DayTrafficDensityMultiplier,
                pedestrianActivityMultiplier: DayPedestrianActivityMultiplier);
        }
    }
}
