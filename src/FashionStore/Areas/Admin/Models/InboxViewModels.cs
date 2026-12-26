using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;

namespace FashionStore.Areas.Admin.Models;

public record MessageListViewModel(bool ShowAll, int UnreadCount, PagedList<ContactMessage> Rows);
public record SubscriberListViewModel(string? Q, PagedList<NewsletterSubscriber> Rows);
