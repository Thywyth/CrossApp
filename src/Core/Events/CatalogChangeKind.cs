namespace Core.Events;

// Вид зміни каталогу: які зміни стану складу вважаються подіями.
// Updated (тиждень 10) — повна заміна товару через PUT у Api.
public enum CatalogChangeKind { Added, Received, Issued, Removed, Updated }
