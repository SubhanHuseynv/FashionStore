namespace FashionStore.Models.Enums;

// Bazada mətn kimi saxlanır: sıranın dəyişməsi köhnə məlumatı pozmur, SQL-də də oxunaqlıdır.

public enum Gender { Women, Men }

public enum OrderStatus { Pending, Confirmed, Processing, Shipped, Delivered, Cancelled }

public enum PaymentMethod { CashOnDelivery }

public enum PaymentStatus { Pending, Paid, Refunded }

/// <summary>Status tarixçəsindəki qeydin növü. Correction və Reopened səbəb tələb edir.</summary>
public enum OrderStatusChangeType { Created, Transition, Correction, Cancellation, Reopened }

/// <summary>Status dəyişikliyinin stoka təsiri.</summary>
public enum StockEffect { None, Deducted, Restored }

public enum StockMovementType { Initial, Order, OrderCancelled, OrderReopened, ManualIncrease, ManualDecrease }

public enum ReviewStatus { Pending, Approved, Rejected }

public enum DiscountType { Percentage, FixedAmount }

public enum BannerPlacement { HomeHero, HomeWomen, HomeMen, HomePromo }
