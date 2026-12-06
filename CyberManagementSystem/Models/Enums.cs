namespace CyberManagementSystem.Models;

// The ERD declares these columns as ENUM. The documents do not list the values,
// so the values below are our assumption (see README, "Assumptions").

/// <summary>USER.role (FR-02).</summary>
public enum UserRole { Admin, Staff, Customer }

/// <summary>DEVICE.type.</summary>
public enum DeviceType { PC, Console }

/// <summary>DEVICE.status (FR-06).</summary>
public enum DeviceStatus { Available, Busy, Maintenance }

/// <summary>SESSION.status. A session is Active, Paused or Closed.</summary>
public enum SessionStatus { Active, Paused, Closed }

/// <summary>PAYMENT.method.</summary>
public enum PaymentMethod { Cash, Card }
