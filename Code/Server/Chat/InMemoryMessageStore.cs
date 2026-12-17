using UDM08.Shared.DTOs;

namespace Server.Chat;

public sealed class InMemoryMessageStore {
    
    private readonly object _lock = new();

    private readonly Dictionary<string, MessageDto> _messageById = new();

    private readonly Dictionary<string, List<MessageDto>> _messageByConversation = new();


 // ham nay de build key conversation 2 user (user A gui cho B hay B gui A deu giong nhau)
    public static string BuildConversationKey(string userA, string userB) {

        if(string.CompareOrdinal(userA, userB) <= 0) return $"{userA}:{userB}";

        return $"{userB}:{userA}";


    }


//    neu key conversation chua ton tai thi luu vao list 
public void Save(MessageDto message) {
        
        lock (_lock) {
            _messageById[message.MessageId] = message;

            string key = BuildConversationKey(message.SenderId, message.RecipientId);

            if(!_messageByConversation.TryGetValue(key, out List<MessageDto>? list)) {

                list = new List<MessageDto>();

                _messageByConversation[key] = list;



            }    

            list.Add(message);

        }
        
    }

    public MessageDto? GetById(string messageId) {

        lock (_lock) {
            if(_messageById.TryGetValue(messageId, out MessageDto? message))
                return message;

            return null;

        }
        
    }   

    public List<MessageDto> GetConversationMessage(string userA, string userB) {

        string key = BuildConversationKey(userA, userB);

        lock (_lock) {
            if (_messageByConversation.TryGetValue(key, out List<MessageDto>? list))
                return new List<MessageDto>(list);

        return new List<MessageDto>();    

        }
        

    }




}
