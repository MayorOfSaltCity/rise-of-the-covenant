using System;
namespace Covenant.Persistence {
 public static class SaveMigration {
 public static SaveDocument Upgrade(SaveDocument document){if(document==null)throw new ArgumentNullException(nameof(document));switch(document.Version){case 1:document.Version=2;break;case 2:break;default:throw new NotSupportedException("Unsupported save version");}return document;}
 }
}